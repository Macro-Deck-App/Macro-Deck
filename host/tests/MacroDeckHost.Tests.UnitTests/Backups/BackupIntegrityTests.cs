using System.Net;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text.Json;
using MacroDeck.Localization;
using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Secrets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Secrets;
using MacroDeckHost.Localization;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MacroDeckHost.Tests.UnitTests.Backups;

// A backup is what the user falls back on, so it must never look complete when it is not, and the key that
// opens it must never change behind the user's back.
[NonParallelizable]
public class BackupIntegrityTests
{
	private InProcessHost _host = null!;
	private readonly UnreadableSecrets _unreadable = new();

	[SetUp]
	public async Task SetUp()
	{
		_unreadable.Active = false;
		_unreadable.BeforeCreate = null;
		_host = await InProcessHost.StartAsync(services =>
		{
			services.RemoveAll<ISecretService>();
			services.AddScoped<ISecretService>(provider => new FailingSecretService(
				ActivatorUtilities.CreateInstance<SecretService>(provider),
				_unreadable));
		});
	}

	[TearDown]
	public async Task TearDown()
	{
		await _host.DisposeAsync();
	}

	[Test]
	public async Task A_backup_that_could_not_read_a_file_says_it_is_incomplete()
	{
		var resources = Path.Combine(new MacroDeckPaths().DataRootDirectory, "resources");
		Directory.CreateDirectory(resources);
		var unreadable = Path.Combine(resources, "in-use.bin");
		await File.WriteAllBytesAsync(unreadable, new byte[1024]);

		JsonElement created;
		using (MakeUnreadable(unreadable))
		{
			created = await CreateBackup();
		}

		var notifications = _host.Services.GetRequiredService<IUserNotificationStore>().Snapshot();
		var incomplete = await IncompleteTitle();
		Assert.Multiple(() =>
		{
			Assert.That(created.GetProperty("success").GetBoolean(), Is.True, created.ToString());
			Assert.That(notifications.Select(notification => notification.Title),
				Does.Contain(incomplete));
		});
	}

	[Test]
	public async Task A_backup_of_readable_files_raises_no_incomplete_warning()
	{
		var created = await CreateBackup();

		var notifications = _host.Services.GetRequiredService<IUserNotificationStore>().Snapshot();
		var incomplete = await IncompleteTitle();
		Assert.Multiple(() =>
		{
			Assert.That(created.GetProperty("success").GetBoolean(), Is.True, created.ToString());
			Assert.That(notifications.Select(notification => notification.Title),
				Does.Not.Contain(incomplete));
		});
	}

	[Test]
	public async Task A_recovery_key_replaced_because_it_became_unreadable_reads_as_never_shown()
	{
		Assert.That((await CreateBackup()).GetProperty("success").GetBoolean(), Is.True);
		await _host.SendAsync(HttpMethod.Post, "/api/backups/recovery-key/acknowledge", loopback: true);
		var exported = await RecoveryKeyState();

		_unreadable.Active = true;
		var whileUnreadable = await CreateBackup();
		_unreadable.Active = false;
		var afterwards = await RecoveryKeyState();

		Assert.Multiple(() =>
		{
			Assert.That(exported.GetProperty("exportedAt").ValueKind, Is.EqualTo(JsonValueKind.String));
			Assert.That(whileUnreadable.GetProperty("success").GetBoolean(), Is.True, whileUnreadable.ToString());
			Assert.That(afterwards.GetProperty("keyId").GetString(),
				Is.Not.EqualTo(exported.GetProperty("keyId").GetString()));
			Assert.That(afterwards.TryGetProperty("exportedAt", out var exportedAt)
				&& exportedAt.ValueKind == JsonValueKind.String,
				Is.False,
				"the replacement key still reads as the one the user saved");
		});
	}

	[Test]
	public async Task An_unreadable_recovery_key_is_replaced_and_shown_once_when_a_new_one_is_requested()
	{
		var original = await CreateRecoveryKey();
		await CorruptStoredRecoveryKey();
		var missing = await RecoveryKeyState();

		var replaced = await CreateRecoveryKey();
		var again = await CreateRecoveryKey();

		Assert.Multiple(() =>
		{
			Assert.That(missing.GetProperty("availability").GetString(), Is.EqualTo("Missing"));
			Assert.That(replaced.GetProperty("success").GetBoolean(), Is.True, replaced.ToString());
			Assert.That(replaced.GetProperty("availability").GetString(), Is.EqualTo("Available"));
			Assert.That(KeyOf(replaced), Is.Not.Null.And.Not.EqualTo(KeyOf(original)));
			Assert.That(replaced.GetProperty("keyId").GetString(),
				Is.Not.EqualTo(original.GetProperty("keyId").GetString()));
			Assert.That(KeyOf(again), Is.Null, "a key that exists must never be handed out a second time");
		});
	}

	[Test]
	public async Task A_key_a_backup_made_in_place_of_an_unreadable_one_is_not_replaced_by_a_new_request()
	{
		await CreateRecoveryKey();
		await CorruptStoredRecoveryKey();
		Assert.That((await CreateBackup()).GetProperty("success").GetBoolean(), Is.True);
		var backupKeyId = (await RecoveryKeyState()).GetProperty("keyId").GetString();

		var requested = await CreateRecoveryKey();

		Assert.Multiple(() =>
		{
			Assert.That(KeyOf(requested), Is.Null);
			Assert.That(requested.GetProperty("keyId").GetString(), Is.EqualTo(backupKeyId));
		});
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task A_network_admin_can_have_a_recovery_key_created_but_never_receives_it(bool replacesUnreadableKey)
	{
		if (replacesUnreadableKey)
		{
			await CreateRecoveryKey();
			await CorruptStoredRecoveryKey();
		}

		var token = await NetworkAdminToken();
		var created = await PostFromNetwork("/api/backups/recovery-key", token);
		var again = await PostFromNetwork("/api/backups/recovery-key", token);
		var body = await created.Content.ReadAsStringAsync();
		var bodyAgain = await again.Content.ReadAsStringAsync();
		var state = await RecoveryKeyState();
		var revealed = await RevealRecoveryKey();

		Assert.Multiple(() =>
		{
			Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(state.GetProperty("availability").GetString(), Is.EqualTo("Available"));
			Assert.That(IsExported(state), Is.False, "nobody has seen the key yet");
			Assert.That(KeyOf(revealed), Is.Not.Null, "the desktop user can still see the key");
			Assert.That(revealed.GetProperty("keyId").GetString(), Is.EqualTo(state.GetProperty("keyId").GetString()));
			Assert.That(body, Does.Not.Contain(KeyOf(revealed)!));
			Assert.That(bodyAgain, Does.Not.Contain(KeyOf(revealed)!));
		});
	}

	[Test]
	public async Task A_network_admin_cannot_confirm_that_the_recovery_key_was_saved()
	{
		Assert.That((await CreateBackup()).GetProperty("success").GetBoolean(), Is.True);

		var refused = await PostFromNetwork("/api/backups/recovery-key/acknowledge", await NetworkAdminToken());
		var afterRefusal = await RecoveryKeyState();
		await _host.SendAsync(HttpMethod.Post, "/api/backups/recovery-key/acknowledge", loopback: true);
		var afterDesktop = await RecoveryKeyState();

		Assert.Multiple(() =>
		{
			Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
			Assert.That(IsExported(afterRefusal), Is.False);
			Assert.That(IsExported(afterDesktop), Is.True);
		});
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task Overlapping_requests_settle_on_the_key_the_desktop_was_shown(bool replacesUnreadableKey)
	{
		if (replacesUnreadableKey)
		{
			await CreateRecoveryKey();
			await CorruptStoredRecoveryKey();
		}

		var token = await NetworkAdminToken();
		var firstIsStoring = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var secondIsStoring = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_unreadable.BeforeCreate = async () =>
		{
			if (firstIsStoring.TrySetResult())
			{
				await Task.WhenAny(secondIsStoring.Task, Task.Delay(TimeSpan.FromSeconds(1)));
			}
			else
			{
				secondIsStoring.TrySetResult();
			}
		};

		var network = PostFromNetwork("/api/backups/recovery-key", token);
		await firstIsStoring.Task;
		var shownToDesktop = await CreateRecoveryKey();
		var createdFromNetwork = await InProcessHost.ReadJsonAsync(await network);
		_unreadable.BeforeCreate = null;
		var stored = await RevealRecoveryKey();

		Assert.Multiple(() =>
		{
			Assert.That(secondIsStoring.Task.IsCompleted, Is.False, "a second key was created");
			Assert.That(KeyOf(shownToDesktop), Is.Null.Or.EqualTo(KeyOf(stored)));
			Assert.That(createdFromNetwork.GetProperty("keyId").GetString(),
				Is.EqualTo(stored.GetProperty("keyId").GetString()));
		});
	}

	private async Task<string> NetworkAdminToken()
	{
		await _host.SetUpAccountAsync();

		return await _host.LoginTokenAsync("admin");
	}

	private async Task<HttpResponseMessage> PostFromNetwork(string path, string token)
	{
		return await _host.SendAsync(HttpMethod.Post, path, new { includeKey = true }, token);
	}

	private async Task<JsonElement> RevealRecoveryKey()
	{
		return await InProcessHost.ReadJsonAsync(await _host.SendAsync(HttpMethod.Post,
			"/api/backups/recovery-key/reveal",
			new { confirm = true },
			loopback: true));
	}

	private static bool IsExported(JsonElement state)
	{
		return state.TryGetProperty("exportedAt", out var exportedAt) && exportedAt.ValueKind == JsonValueKind.String;
	}

	private async Task<JsonElement> CreateRecoveryKey()
	{
		return await InProcessHost.ReadJsonAsync(await _host.SendAsync(HttpMethod.Post,
			"/api/backups/recovery-key",
			new { },
			loopback: true));
	}

	private static string? KeyOf(JsonElement response)
	{
		return response.TryGetProperty("key", out var key) && key.ValueKind == JsonValueKind.String
			? key.GetString()
			: null;
	}

	private async Task CorruptStoredRecoveryKey()
	{
		using var scope = _host.Services.CreateScope();
		var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
		var secrets = scope.ServiceProvider.GetRequiredService<ISecretRepository>();
		var preference = await preferences.GetByKey(AppPreferenceService.BackupRecoveryKeySecretIdKey);
		var secret = (await secrets.GetById(Guid.Parse(preference!.Value)))!;
		secret.EncryptedValue = "not-a-protected-payload";
		await secrets.Update(secret);
	}

	private async Task<JsonElement> CreateBackup()
	{
		return await InProcessHost.ReadJsonAsync(await _host.SendAsync(HttpMethod.Post,
			"/api/backups",
			new { note = "integrity" },
			loopback: true));
	}

	private async Task<string> IncompleteTitle()
	{
		using var scope = _host.Services.CreateScope();
		var culture = (await scope.ServiceProvider.GetRequiredService<IAppPreferenceService>().GetLocalization())
			.Culture;
		return _host.Services.GetRequiredService<ILocalizationResolver>()
			.Resolve(AppStrings.Notifications.Backup.Incomplete(), culture);
	}

	private async Task<JsonElement> RecoveryKeyState()
	{
		return await InProcessHost.ReadJsonAsync(await _host.SendAsync(HttpMethod.Get,
			"/api/backups/recovery-key",
			loopback: true));
	}

	private static IDisposable MakeUnreadable(string path)
	{
		if (OperatingSystem.IsWindows())
		{
			return new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
		}

		return new NoPermissions(path);
	}

	[UnsupportedOSPlatform("windows")]
	private sealed class NoPermissions : IDisposable
	{
		private readonly string _path;
		private readonly UnixFileMode _previous;

		public NoPermissions(string path)
		{
			_path = path;
			_previous = File.GetUnixFileMode(path);
			File.SetUnixFileMode(path, UnixFileMode.None);
		}

		public void Dispose()
		{
			File.SetUnixFileMode(_path, _previous);
		}
	}

	private sealed class UnreadableSecrets
	{
		public bool Active { get; set; }

		public Func<Task>? BeforeCreate { get; set; }
	}

	// What a lost DataProtection key looks like to the secret store: the row is there, the value is not.
	private sealed class FailingSecretService(ISecretService inner, UnreadableSecrets unreadable) : ISecretService
	{
		public async Task<Guid> Create(string value, SecretKind kind)
		{
			if (unreadable.BeforeCreate is { } beforeCreate)
			{
				await beforeCreate();
			}

			return await inner.Create(value, kind);
		}

		public Task<bool> Replace(Guid id, string value)
		{
			return inner.Replace(id, value);
		}

		public Task<bool> Delete(Guid id)
		{
			return inner.Delete(id);
		}

		public Task<Guid?> Clone(Guid id)
		{
			return inner.Clone(id);
		}

		public Task<string?> Reveal(Guid id)
		{
			return inner.Reveal(id);
		}

		public Task<string?> Resolve(Guid id)
		{
			return unreadable.Active ? throw new CryptographicException("The key ring changed.") : inner.Resolve(id);
		}

		public Task<SecretMaterial?> ExportForArchive(Guid id)
		{
			return inner.ExportForArchive(id);
		}
	}
}

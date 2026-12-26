using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Reset;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using Microsoft.Extensions.DependencyInjection;
using ILogger = Serilog.ILogger;

namespace MacroDeckHost.Infrastructure.Reset;

public sealed class InstallationResetService : IInstallationResetService, IDisposable
{
	private readonly IKeyRingProtectionService _keyRing;
	private readonly KekStoreIdentity _identity;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly ILogger _logger;
	private readonly DurableJsonFile _file;
	private readonly string _markerPath;
	private readonly SemaphoreSlim _gate = new(1, 1);

	public InstallationResetService(
		IMacroDeckPaths paths,
		IKeyRingProtectionService keyRing,
		KekStoreIdentity identity,
		IServiceScopeFactory scopeFactory,
		ILogger logger)
	{
		_keyRing = keyRing;
		_identity = identity;
		_scopeFactory = scopeFactory;
		_logger = logger.ForContext<InstallationResetService>();
		_file = new DurableJsonFile("pending reset", PersistenceJsonOptions.Default, _logger);
		_markerPath = PendingResetApplier.MarkerPath(paths);
	}

	public bool Pending => File.Exists(_markerPath);

	public async Task<Result<InstallationResetError>> Request(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			if (_keyRing.Status.State != KeyRingProtectionState.Locked)
			{
				return Result.Fail(InstallationResetError.NotLocked);
			}

			_file.Write(_markerPath,
				new PendingResetDocument
				{
					ResetId = Guid.NewGuid(),
					KeystoreService = _identity.Service,
					KeystoreAccount = _identity.Account,
					McpTokenIds = await ReadMcpTokenIds()
				});
			_logger.Warning("A reset of this installation was requested; the next start deletes its data");

			return Result.Ok<InstallationResetError>();
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			_logger.Error(e, "The requested reset could not be stored");

			return Result.Fail(InstallationResetError.NotStored);
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task<Result<InstallationResetError>> Withdraw(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			if (File.Exists(_markerPath))
			{
				File.Delete(_markerPath);
				_logger.Information("The pending reset was withdrawn");
			}

			return Result.Ok<InstallationResetError>();
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			_logger.Error(e, "The pending reset could not be withdrawn");

			return Result.Fail(InstallationResetError.ResetPending);
		}
		finally
		{
			_gate.Release();
		}
	}

	public void Dispose()
	{
		_gate.Dispose();
	}

	private async Task<List<Guid>> ReadMcpTokenIds()
	{
		try
		{
			await using var scope = _scopeFactory.CreateAsyncScope();
			var tokens = await scope.ServiceProvider.GetRequiredService<IMcpAccessTokenRepository>().GetAll();

			return [.. tokens.Where(token => token.RevokedAt is null).Select(token => token.Id)];
		}
		catch (Exception e)
		{
			_logger.Warning(e, "Could not read the MCP tokens; their entries in the system keystore will remain");

			return [];
		}
	}
}

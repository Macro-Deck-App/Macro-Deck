using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.MusicPlayer;
using MacroDeckHost.Application.Persistence;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Application.Variables.Colors;
using MacroDeckHost.Application.Variables.Files;
using MacroDeckHost.Application.Variables.Templates;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Identity;
using Mediator;
using ILogger = Serilog.ILogger;
using VariableWriteStatus = MacroDeck.Sdk.Variables.VariableWriteStatus;

namespace MacroDeckHost.Application.Services;

public class VariableService : IVariableService
{
	private readonly VariableRegistry _registry;
	private readonly IUserVariableStore _userStore;
	private readonly IMediator _mediator;
	private readonly VariableCatalogProviders _providers;
	private readonly IVariableRefreshSignal _refreshSignal;
	private readonly IMusicPlayerPollNudge _musicPlayerPollNudge;
	private readonly FileVariableSynchronizer _files;
	private readonly TemplateVariableSynchronizer _templates;
	private readonly ILogger _logger;

	public VariableService(
		VariableRegistry registry,
		IUserVariableStore userStore,
		IMediator mediator,
		VariableCatalogProviders providers,
		IVariableRefreshSignal refreshSignal,
		IMusicPlayerPollNudge musicPlayerPollNudge,
		FileVariableSynchronizer files,
		TemplateVariableSynchronizer templates,
		ILogger logger)
	{
		_registry = registry;
		_userStore = userStore;
		_mediator = mediator;
		_providers = providers;
		_refreshSignal = refreshSignal;
		_musicPlayerPollNudge = musicPlayerPollNudge;
		_files = files;
		_templates = templates;
		_logger = logger;
	}

	public Task<IReadOnlyList<VariableEntity>> GetAll()
	{
		return Task.FromResult(_registry.GetAll());
	}

	public Task<IReadOnlyList<VariableEntity>> GetByScope(VariableScope scope, string? scopeRefId)
	{
		return Task.FromResult(_registry.GetByScope(scope, scopeRefId));
	}

	public Task<VariableEntity?> GetById(Guid id)
	{
		return Task.FromResult(_registry.GetById(id));
	}

	public Task<IReadOnlyList<VariableEntity>> GetByOwnerIntegration(string integrationId)
	{
		return Task.FromResult(_registry.GetByOwnerIntegration(integrationId));
	}

	public Task<VariableEntity?> Resolve(string name, VariableScope contextScope, string? contextScopeRefId)
	{
		return Resolve(name, VariableScopeChain.Of(contextScope, contextScopeRefId));
	}

	public Task<VariableEntity?> Resolve(string name, VariableScopeChain chain)
	{
		if (!VariableNameSanitizer.IsValid(name))
		{
			return Task.FromResult<VariableEntity?>(null);
		}

		foreach (var layer in chain.Layers)
		{
			var local = _registry.FindByName(layer.Scope, layer.ScopeRefId, name);
			if (local is not null)
			{
				return Task.FromResult<VariableEntity?>(local);
			}
		}

		return Task.FromResult(_registry.FindByName(VariableScope.Global, null, name));
	}

	public Task<Result<VariableEntity, VariableError>> CreateUserVariable(
		string name,
		VariableScope scope,
		string? scopeRefId,
		VariableType type,
		object? initialValue,
		int? decimalPlaces,
		VariableFileSource? fileSource = null,
		VariableTemplateSource? templateSource = null)
	{
		return CreateInternal(name,
			scope,
			scopeRefId,
			type,
			initialValue,
			decimalPlaces,
			VariableClassification.User,
			null,
			fileSource: fileSource,
			templateSource: templateSource);
	}

	public async Task<Result<VariableEntity, VariableError>> UpdateUserVariable(
		Guid id,
		string? name,
		int? decimalPlaces,
		VariableFileSource? fileSource = null,
		VariableTemplateSource? templateSource = null)
	{
		var entity = _registry.GetById(id);
		if (entity is null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotFound, "Variable not found");
		}

		if (entity.Classification != VariableClassification.User)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotEditable,
				"Only user-classified variables can be renamed or have their precision changed");
		}

		if (fileSource is not null && templateSource is not null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError,
				"A variable reads either from a file or from a template");
		}

		if (templateSource is not null)
		{
			return await UpdateTemplate(entity, name, decimalPlaces, templateSource);
		}

		if (entity.TemplateSource is not null
			&& name is not null
			&& _templates.WouldCloseCycle(entity, CanonicalName(name), entity.TemplateSource.Template))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.CircularTemplate,
				"The template would read the renamed variable itself");
		}

		if (fileSource is null)
		{
			var updated = await ApplyUpdate(entity, name, null, decimalPlaces, null);
			if (updated.Success && entity.FileSource is not null && decimalPlaces.HasValue)
			{
				await _files.RefreshAsync(entity.Id);
			}

			if (updated.Success && entity.TemplateSource is not null && decimalPlaces.HasValue)
			{
				await _templates.ChangeAsync(entity.Id, null);
			}

			return updated;
		}

		if (entity.FileSource is null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError,
				"Only a variable that reads from a file can change its file source");
		}

		if (NormalizeFileSource(fileSource) is not { } normalized)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidFilePath,
				"The file path must be a full path to a file");
		}

		var result = await ApplyUpdate(entity, name, null, decimalPlaces, null);
		if (!result.Success)
		{
			return result;
		}

		if (normalized == entity.FileSource)
		{
			if (decimalPlaces.HasValue)
			{
				await _files.RefreshAsync(entity.Id);
			}

			return result;
		}

		// The synchronizer switches first, so turning write-back on never accepts a write that misses the
		// file; turning it off may briefly keep one, and the refresh below restores the file's value.
		_files.ChangeSource(entity.Id, normalized);
		entity.FileSource = normalized;
		PersistUserVariables();
		await _mediator.Publish(new VariableUpdatedNotification(entity));
		await _files.RefreshAsync(entity.Id);
		return Result.Ok<VariableEntity, VariableError>(entity);
	}

	private async Task<Result<VariableEntity, VariableError>> UpdateTemplate(
		VariableEntity entity,
		string? name,
		int? decimalPlaces,
		VariableTemplateSource templateSource)
	{
		if (entity.TemplateSource is null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError,
				"Only a variable that reads from a template can change its template");
		}

		if (_templates.FindParseError(templateSource.Template) is { } parseError)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidTemplate, parseError);
		}

		var finalName = name is null ? entity.Name : CanonicalName(name);
		if (_templates.WouldCloseCycle(entity, finalName, templateSource.Template))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.CircularTemplate,
				"The template reads itself through other template variables");
		}

		if (decimalPlaces is < 0 or > 28)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidValue,
				"decimalPlaces must be between 0 and 28");
		}

		// Precision changes with the template under the synchronizer's lock, so a render in between
		// cannot announce a value with the old template and the new precision.
		var result = await ApplyUpdate(entity, name, null, null, null);
		if (!result.Success)
		{
			return result;
		}

		if (!await _templates.ChangeAsync(entity.Id, templateSource, decimalPlaces))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.CircularTemplate,
				"The template reads itself through other template variables");
		}

		PersistUserVariables();
		return result;
	}

	private static string CanonicalName(string name)
	{
		return VariableNameSanitizer.IsValid(name) ? name : VariableNameSanitizer.Sanitize(name);
	}

	public async Task<Result<VariableEntity, VariableError>> SetValue(
		Guid id,
		object? value,
		CancellationToken cancellationToken = default)
	{
		var entity = _registry.GetById(id);
		if (entity is null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotFound, "Variable not found");
		}

		if (IsNonFinite(value))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidValue,
				"A variable value must be a finite number");
		}

		switch (entity.Classification)
		{
			case VariableClassification.User when entity.TemplateSource is not null:
				return Result.Fail<VariableEntity, VariableError>(VariableError.TemplateReadOnly,
					$"Variable '{entity.Name}' computes its value from a template");

			case VariableClassification.User when entity.FileSource is { AllowWriteBack: false }:
				return Result.Fail<VariableEntity, VariableError>(VariableError.FileReadOnly,
					$"Variable '{entity.Name}' reads its value from a file and does not write back");

			case VariableClassification.User when entity.FileSource is not null:
				return await ApplyWithWriteBack(entity, value);

			case VariableClassification.User:
				return await ApplyUpdate(entity, null, value, null, null);

			case VariableClassification.Widget:
				return Result.Fail<VariableEntity, VariableError>(VariableError.NotWritable,
					"A widget-owned variable is written by its widget, not from outside");

			default:
				return await DispatchToOwner(entity, value, cancellationToken);
		}
	}

	// The declaration is the gate, so a variable whose owner declares no write capability is refused
	// without the provider being contacted at all - that is what lets a client decide before a write
	// whether to offer an editing control.
	private async Task<Result<VariableEntity, VariableError>> DispatchToOwner(
		VariableEntity entity,
		object? value,
		CancellationToken cancellationToken)
	{
		if (entity.Write is null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotWritable,
				$"Variable '{entity.Name}' does not accept writes");
		}

		var ownerIntegrationId = entity.OwnerIntegrationId;
		if (ownerIntegrationId is null || entity.DefinitionId is null)
		{
			_logger.Information("Refused a write to variable '{Variable}': it has no reachable owner", entity.Name);
			return Result.Fail<VariableEntity, VariableError>(VariableError.OwnerUnavailable,
				$"Variable '{entity.Name}' has no reachable owner");
		}

		var provider = _providers.ResolveOwner(ownerIntegrationId);
		if (provider is null)
		{
			_logger.Information(
				"Refused a write to variable '{Variable}': integration '{IntegrationId}' is not currently available "
				+ "(not registered, disabled, not initialized or not offering variables)",
				entity.Name,
				ownerIntegrationId);
			return Result.Fail<VariableEntity, VariableError>(VariableError.OwnerUnavailable,
				$"Integration '{ownerIntegrationId}' is not currently available");
		}

		var result = await provider.SetValueAsync(entity.DefinitionId, value, cancellationToken)
			.ConfigureAwait(false);

		if (result.Status != VariableWriteStatus.Applied)
		{
			// Only the literal half of the provider's message, for diagnostics: a localized one would come
			// through as its key here, and the set-value handlers answer every status with the host's own text.
			return Result.Fail<VariableEntity, VariableError>(ErrorOf(result.Status), result.Message.Literal);
		}

		// Applied means the provider took the value, not that the host has seen the result: the
		// authoritative value arrives on the read side, so the entity is returned un-echoed and the two
		// signals below are what pull that read forward.
		_refreshSignal.RequestRefresh(ownerIntegrationId, entity.Id);
		_musicPlayerPollNudge.NoteActionExecuted(ownerIntegrationId);

		return Result.Ok<VariableEntity, VariableError>(entity);
	}

	private async Task<Result<VariableEntity, VariableError>> ApplyWithWriteBack(VariableEntity entity, object? value)
	{
		var ticket = _files.RequestWrite(entity.Id);
		try
		{
			return await ApplyUpdate(entity, null, value, null, null);
		}
		finally
		{
			if (ticket is not null)
			{
				_files.EnqueueWrite(ticket, entity.Value);
			}
		}
	}

	private static VariableFileSource? NormalizeFileSource(VariableFileSource source)
	{
		return VariableFileText.IsValidPath(source.Path)
			? source with { Path = Path.GetFullPath(source.Path) }
			: null;
	}

	private static VariableError ErrorOf(VariableWriteStatus status)
	{
		return status switch
		{
			VariableWriteStatus.NotWritable => VariableError.NotWritable,
			VariableWriteStatus.NotFound => VariableError.NotFound,
			VariableWriteStatus.Unavailable => VariableError.OwnerUnavailable,
			VariableWriteStatus.InvalidValue => VariableError.InvalidValue,
			_ => VariableError.WriteFailed
		};
	}

	private static bool IsNonFinite(object? value)
	{
		return value is double d && !double.IsFinite(d) || value is float f && !float.IsFinite(f);
	}

	public async Task<Result<VariableError>> DeleteUserVariable(Guid id)
	{
		var entity = _registry.GetById(id);
		if (entity is null)
		{
			return Result.Fail(VariableError.NotFound, "Variable not found");
		}

		if (entity.Classification != VariableClassification.User)
		{
			return Result.Fail(VariableError.NotEditable, "Only user-classified variables can be deleted");
		}

		_registry.Remove(id);
		_files.Detach(id);
		_templates.Forget(id);
		PersistUserVariables();
		await _mediator.Publish(new VariableDeletedNotification(entity));
		return Result.Ok<VariableError>();
	}

	public async Task<Result<VariableEntity, VariableError>> CreateIntegrationVariable(
		string integrationId,
		string name,
		VariableScope scope,
		string? scopeRefId,
		VariableType type,
		object? initialValue,
		int? decimalPlaces,
		string? definitionId = null,
		VariableDeclaration? declaration = null,
		VariableUpdateMode updateMode = VariableUpdateMode.Polled,
		bool publishedByHost = false)
	{
		if (string.IsNullOrWhiteSpace(integrationId))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError, "integrationId required");
		}

		var canonicalName = VariableNameSanitizer.IsValid(name) ? name : VariableNameSanitizer.Sanitize(name);
		var resolvedDefinitionId = definitionId ?? MacroDeck.Sdk.Variables.VariableDefinitionId.FromName(canonicalName);

		if (resolvedDefinitionId is not null && !MacroDeckId.IsValidLocalId(resolvedDefinitionId, LocalIdKind.Declared))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidName,
				$"Variable definition id '{resolvedDefinitionId}' must be lowercase and hyphen-separated");
		}

		var reused = await TryReuseByDefinition(integrationId,
			resolvedDefinitionId,
			LocalIdKind.Declared,
			scope,
			scopeRefId,
			type,
			canonicalName,
			declaration);
		if (reused is not null)
		{
			return publishedByHost && reused is { Success: true, Data.PublishedByHost: false }
				? Result.Fail<VariableEntity, VariableError>(VariableError.AlreadyExists,
					$"Integration '{integrationId}' already owns a variable named '{canonicalName}'")
				: reused;
		}

		return await CreateInternal(name,
			scope,
			scopeRefId,
			type,
			initialValue,
			decimalPlaces,
			VariableClassification.Integration,
			integrationId,
			resolvedDefinitionId,
			declaration,
			updateMode,
			publishedByHost: publishedByHost);
	}

	public async Task<Result<VariableEntity, VariableError>> MaterializeCatalogVariable(
		string integrationId,
		string resourceId,
		string name,
		VariableType type,
		int? decimalPlaces,
		VariableDeclaration? declaration = null)
	{
		if (string.IsNullOrWhiteSpace(integrationId))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError, "integrationId required");
		}

		if (!MacroDeckId.IsValidLocalId(resourceId, LocalIdKind.Resource))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidName,
				$"Catalog variable resource id '{resourceId}' is not a valid resource id");
		}

		var canonicalName = VariableNameSanitizer.IsValid(name) ? name : VariableNameSanitizer.Sanitize(name);

		var reused = await TryReuseByDefinition(integrationId,
			resourceId,
			LocalIdKind.Resource,
			VariableScope.Global,
			null,
			type,
			canonicalName,
			declaration);
		if (reused is not null)
		{
			return reused;
		}

		return await CreateInternal(canonicalName,
			VariableScope.Global,
			null,
			type,
			null,
			decimalPlaces,
			VariableClassification.Integration,
			integrationId,
			resourceId,
			declaration,
			VariableUpdateMode.Pushed);
	}

	// Shared by the eager and the on-demand path so re-registering the same qualified definition keeps
	// resolving to the same logical variable - the property a reconnecting plugin and a rehydrated binding
	// both depend on. Returns null when nothing is registered under that definition yet.
	private async Task<Result<VariableEntity, VariableError>?> TryReuseByDefinition(
		string integrationId,
		string? definitionId,
		LocalIdKind localIdKind,
		VariableScope scope,
		string? scopeRefId,
		VariableType type,
		string canonicalName,
		VariableDeclaration? declaration)
	{
		if (definitionId is null
			|| !QualifiedId.TryCreate(integrationId, definitionId, localIdKind, out var qualified)
			|| _registry.FindByDefinition(qualified) is not { } existing)
		{
			return null;
		}

		var sameIdentity = existing.Classification == VariableClassification.Integration
			&& string.Equals(existing.OwnerIntegrationId, integrationId, StringComparison.Ordinal)
			&& existing.Scope == scope
			&& existing.ScopeRefId == scopeRefId
			&& existing.Type == type
			&& string.Equals(existing.DefinitionId, definitionId, StringComparison.Ordinal);

		if (!sameIdentity)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.AlreadyExists,
				$"Integration '{integrationId}' already declares definition id '{definitionId}' "
				+ $"for variable '{existing.Name}'. Definition ids must be unique within an integration.");
		}

		// A configuration can be renamed and a provider can revise a unit or a write capability without the
		// variable's name changing, so the declaration has to be refreshed on re-registration or it stays
		// whatever it was when the host first saw the instance.
		var declarationChanged = ApplyDeclaration(existing, declaration);

		if (string.Equals(existing.Name, canonicalName, StringComparison.Ordinal))
		{
			if (declarationChanged)
			{
				await _mediator.Publish(new VariableUpdatedNotification(existing));
			}

			return Result.Ok<VariableEntity, VariableError>(existing);
		}

		var collision = _registry.FindByName(scope, scopeRefId, canonicalName);
		if (collision is not null && collision.Id != existing.Id)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.AlreadyExists,
				$"A variable named '{canonicalName}' already exists in this scope");
		}

		var previousName = existing.Name;
		if (!_registry.Rename(existing.Id, canonicalName, DateTime.UtcNow))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotFound, "Variable not found");
		}

		await _mediator.Publish(new VariableUpdatedNotification(existing, previousName));
		return Result.Ok<VariableEntity, VariableError>(existing);
	}

	public Task<VariableEntity?> GetByDefinition(QualifiedId definitionId)
	{
		return Task.FromResult(_registry.FindByDefinition(definitionId));
	}

	public async Task<Result<VariableEntity, VariableError>> ReportIntegrationVariableValue(
		string integrationId,
		Guid id,
		object? value,
		VariableBounds? bounds = null)
	{
		var entity = _registry.GetById(id);
		if (entity is null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotFound, "Variable not found");
		}

		if (entity.Classification != VariableClassification.Integration
			|| !string.Equals(entity.OwnerIntegrationId, integrationId, StringComparison.Ordinal))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.NotOwnedByIntegration,
				"Variable is not owned by the calling integration");
		}

		return await ApplyUpdate(entity, null, value, null, bounds);
	}

	public async Task<Result<VariableError>> SetIntegrationVariableAvailability(
		string integrationId,
		Guid id,
		bool available)
	{
		var entity = _registry.GetById(id);
		if (entity is null)
		{
			return Result.Fail(VariableError.NotFound, "Variable not found");
		}

		if (entity.Classification != VariableClassification.Integration
			|| !string.Equals(entity.OwnerIntegrationId, integrationId, StringComparison.Ordinal))
		{
			return Result.Fail(VariableError.NotOwnedByIntegration, "Variable is not owned by the calling integration");
		}

		var wasAvailable = _registry.IsAvailable(id);
		_registry.SetAvailable(id, available);
		if (_registry.IsAvailable(id) != wasAvailable)
		{
			await _mediator.Publish(new VariableUpdatedNotification(entity));
			await _mediator.Publish(new VariableValueChangedNotification(entity, entity.Value));
		}

		return Result.Ok<VariableError>();
	}

	public async Task<Result<VariableError>> DeleteIntegrationVariable(string integrationId, Guid id)
	{
		var entity = _registry.GetById(id);
		if (entity is null)
		{
			return Result.Fail(VariableError.NotFound, "Variable not found");
		}

		if (entity.Classification != VariableClassification.Integration
			|| !string.Equals(entity.OwnerIntegrationId, integrationId, StringComparison.Ordinal))
		{
			return Result.Fail(VariableError.NotOwnedByIntegration, "Variable is not owned by the calling integration");
		}

		_registry.Remove(id);
		await _mediator.Publish(new VariableDeletedNotification(entity));
		return Result.Ok<VariableError>();
	}

	public async Task DeleteByScopeInstance(VariableScope scope, string scopeRefId)
	{
		var existing = _registry.GetByScope(scope, scopeRefId);
		var removedUser = false;
		foreach (var v in existing)
		{
			_registry.Remove(v.Id);
			_files.Detach(v.Id);
			_templates.Forget(v.Id);
			removedUser |= v.Classification == VariableClassification.User;
		}

		if (removedUser)
		{
			PersistUserVariables();
		}

		foreach (var v in existing)
		{
			await _mediator.Publish(new VariableDeletedNotification(v));
		}
	}

	public async Task UpsertWidgetVariable(
		VariableScope scope,
		string scopeRefId,
		string name,
		VariableType type,
		object? value)
	{
		if (string.IsNullOrEmpty(scopeRefId) || !VariableNameSanitizer.IsValid(name))
		{
			return;
		}

		var serialized = VariableValueSerializer.Serialize(type, value, null);
		var existing = _registry.FindByName(scope, scopeRefId, name);
		if (existing is null)
		{
			var entity = NewEntity(name,
				scope,
				scopeRefId,
				type,
				VariableClassification.Widget,
				null,
				serialized,
				null);
			_registry.Upsert(entity);
			await _mediator.Publish(new VariableCreatedNotification(entity));
			return;
		}

		if (existing.Classification != VariableClassification.Widget || existing.Value == serialized)
		{
			return;
		}

		var prevValue = existing.Value;
		existing.Value = serialized;
		existing.UpdatedAt = DateTime.UtcNow;
		_registry.Upsert(existing);
		await _mediator.Publish(new VariableUpdatedNotification(existing));
		await _mediator.Publish(new VariableValueChangedNotification(existing, prevValue));
	}

	public async Task RemoveWidgetVariable(VariableScope scope, string scopeRefId, string name)
	{
		var existing = _registry.FindByName(scope, scopeRefId, name);
		if (existing is null || existing.Classification != VariableClassification.Widget)
		{
			return;
		}

		_registry.Remove(existing.Id);
		await _mediator.Publish(new VariableDeletedNotification(existing));
	}

	public async Task<bool> RestoreUserVariable(VariableEntity snapshot)
	{
		if (snapshot.Classification != VariableClassification.User
			|| snapshot.FileSource is not null
			|| snapshot.TemplateSource is not null
			|| !VariableNameSanitizer.IsValid(snapshot.Name)
			|| !_registry.TryAdd(snapshot, true))
		{
			return false;
		}

		PersistUserVariables();
		await _mediator.Publish(new VariableCreatedNotification(snapshot));
		return true;
	}

	private async Task<Result<VariableEntity, VariableError>> CreateInternal(
		string name,
		VariableScope scope,
		string? scopeRefId,
		VariableType type,
		object? initialValue,
		int? decimalPlaces,
		VariableClassification classification,
		string? ownerIntegrationId,
		string? definitionId = null,
		VariableDeclaration? declaration = null,
		VariableUpdateMode updateMode = VariableUpdateMode.Polled,
		VariableFileSource? fileSource = null,
		VariableTemplateSource? templateSource = null,
		bool publishedByHost = false)
	{
		if (fileSource is not null && templateSource is not null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError,
				"A variable reads either from a file or from a template");
		}

		var canonicalName = VariableNameSanitizer.IsValid(name) ? name : VariableNameSanitizer.Sanitize(name);
		if (!VariableNameSanitizer.IsValid(canonicalName))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidName,
				"Name must match ^[a-z][a-z0-9_]*$");
		}

		if (scope == VariableScope.Global && scopeRefId is not null)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError,
				"Global variables must not have a scopeRefId");
		}

		if (scope != VariableScope.Global && string.IsNullOrEmpty(scopeRefId))
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.ValidationError,
				"Non-global variables require a scopeRefId");
		}

		if (decimalPlaces is < 0 or > 28)
		{
			return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidValue,
				"decimalPlaces must be between 0 and 28");
		}

		if (IsInvalidColor(type, initialValue))
		{
			return InvalidColor(initialValue);
		}

		var entity = NewEntity(canonicalName,
			scope,
			scopeRefId,
			type,
			classification,
			ownerIntegrationId,
			VariableValueSerializer.Serialize(type, initialValue, decimalPlaces),
			decimalPlaces,
			definitionId,
			declaration,
			updateMode);
		entity.PublishedByHost = publishedByHost;
		var available = true;
		if (fileSource is not null)
		{
			if (NormalizeFileSource(fileSource) is not { } normalized)
			{
				return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidFilePath,
					"The file path must be a full path to a file");
			}

			entity.FileSource = normalized;
			var initial = await _files.AttachAsync(entity);
			entity.Value = initial.Value;
			available = initial.Available;
		}

		if (templateSource is not null)
		{
			if (_templates.FindParseError(templateSource.Template) is { } parseError)
			{
				return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidTemplate, parseError);
			}

			entity.TemplateSource = templateSource;
			var evaluation = await _templates.AttachAsync(entity);
			if (evaluation.Error?.Code == VariableTemplateError.CircularReference)
			{
				return Result.Fail<VariableEntity, VariableError>(VariableError.CircularTemplate,
					"The template reads itself through other template variables");
			}

			available = evaluation.Error is null;
		}

		if (!_registry.TryAdd(entity, available))
		{
			_files.Detach(entity.Id);
			_templates.Forget(entity.Id);
			return Result.Fail<VariableEntity, VariableError>(VariableError.AlreadyExists,
				$"A variable named '{canonicalName}' already exists in this scope");
		}

		_files.Activate(entity.Id);

		if (classification == VariableClassification.User)
		{
			PersistUserVariables();
		}

		await _mediator.Publish(new VariableCreatedNotification(entity));
		return Result.Ok<VariableEntity, VariableError>(entity);
	}

	private async Task<Result<VariableEntity, VariableError>> ApplyUpdate(
		VariableEntity entity,
		string? name,
		object? value,
		int? decimalPlaces,
		VariableBounds? bounds)
	{
		var prevValue = entity.Value;
		var prevName = entity.Name;
		var valueChanged = false;
		var metadataChanged = false;

		if (name is not null && name != entity.Name)
		{
			var canonical = VariableNameSanitizer.IsValid(name) ? name : VariableNameSanitizer.Sanitize(name);
			if (!VariableNameSanitizer.IsValid(canonical))
			{
				return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidName,
					"Name must match ^[a-z][a-z0-9_]*$");
			}

			if (canonical != entity.Name)
			{
				var collision = _registry.FindByName(entity.Scope, entity.ScopeRefId, canonical);
				if (collision is not null && collision.Id != entity.Id
					|| !_registry.Rename(entity.Id, canonical, DateTime.UtcNow))
				{
					return Result.Fail<VariableEntity, VariableError>(VariableError.AlreadyExists,
						$"A variable named '{canonical}' already exists in this scope");
				}

				metadataChanged = true;
			}
		}

		if (decimalPlaces.HasValue
			&& entity.Type == VariableType.Numeric
			&& entity.DecimalPlaces != decimalPlaces.Value)
		{
			if (decimalPlaces.Value is < 0 or > 28)
			{
				return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidValue,
					"decimalPlaces must be between 0 and 28");
			}

			entity.DecimalPlaces = decimalPlaces.Value;
			metadataChanged = true;
		}

		if (IsInvalidColor(entity.Type, value))
		{
			return InvalidColor(value);
		}

		if (value is not null)
		{
			var storedValue = VariableValueSerializer.Serialize(entity.Type, value, entity.DecimalPlaces);
			if (storedValue != prevValue)
			{
				entity.Value = storedValue;
				valueChanged = true;
			}
		}

		// A null VariableBounds means "not supplied": an unavailable reading must leave a range that is
		// still correct alone rather than collapsing a slider to zero width for the duration of a blip.
		if (bounds is not null && (entity.Min != bounds.Min || entity.Max != bounds.Max || entity.Step != bounds.Step))
		{
			entity.Min = bounds.Min;
			entity.Max = bounds.Max;
			entity.Step = bounds.Step;
			metadataChanged = true;
		}

		var wasAvailable = _registry.IsAvailable(entity.Id);

		entity.UpdatedAt = DateTime.UtcNow;
		if (entity.FileSource is not null || entity.TemplateSource is not null)
		{
			_registry.UpsertKeepingAvailability(entity);
		}
		else
		{
			_registry.Upsert(entity);
		}

		if (entity.Classification == VariableClassification.User)
		{
			PersistUserVariables();
		}

		var becameAvailable = !wasAvailable && _registry.IsAvailable(entity.Id);
		if (valueChanged || metadataChanged || becameAvailable)
		{
			await _mediator.Publish(new VariableUpdatedNotification(entity,
				string.Equals(prevName, entity.Name, StringComparison.Ordinal) ? null : prevName));
		}

		if (valueChanged || becameAvailable)
		{
			await _mediator.Publish(new VariableValueChangedNotification(entity, prevValue));
		}

		return Result.Ok<VariableEntity, VariableError>(entity);
	}

	private static bool IsInvalidColor(VariableType type, object? value)
	{
		return type == VariableType.Color && value is not null && !RgbaColor.TryParse(value.ToString(), out _);
	}

	private static Result<VariableEntity, VariableError> InvalidColor(object? value)
	{
		return Result.Fail<VariableEntity, VariableError>(VariableError.InvalidValue, $"'{value}' is not a color.");
	}

	private void PersistUserVariables()
	{
		_userStore.Save(_registry.GetAll().Where(v => v.Classification == VariableClassification.User));
	}

	private static VariableEntity NewEntity(
		string name,
		VariableScope scope,
		string? scopeRefId,
		VariableType type,
		VariableClassification classification,
		string? ownerIntegrationId,
		string value,
		int? decimalPlaces,
		string? definitionId = null,
		VariableDeclaration? declaration = null,
		VariableUpdateMode updateMode = VariableUpdateMode.Polled)
	{
		return new VariableEntity
		{
			Id = Guid.CreateVersion7(),
			Name = name,
			Scope = scope,
			ScopeRefId = scopeRefId,
			Type = type,
			Classification = classification,
			OwnerIntegrationId = ownerIntegrationId,
			DefinitionId = definitionId,
			Presentation = declaration?.Presentation,
			Unit = declaration?.Unit,
			SemanticKind = declaration?.SemanticKind,
			IsShareable = declaration?.IsShareable ?? true,
			Attributes = declaration?.Attributes,
			Write = declaration?.Write,
			ValueOptions = declaration?.ValueOptions,
			ValueOptionsSourceId = declaration?.ValueOptionsSourceId,
			HasDynamicValueOptions = declaration?.HasDynamicValueOptions ?? false,
			Value = value,
			UpdateMode = updateMode,
			DecimalPlaces = type == VariableType.Numeric ? decimalPlaces : null,
			CreatedAt = DateTime.UtcNow,
			UpdatedAt = DateTime.UtcNow
		};
	}

	// Static attributes and the write capability are re-applied on every re-registration, so a provider
	// that revises them does not have to wait for the variable to be removed and created again.
	private static bool ApplyDeclaration(VariableEntity entity, VariableDeclaration? declaration)
	{
		// Precision only when the declaration states one: CreateIntegrationVariable also passes its own
		// decimalPlaces argument, and letting a declaration without one blank that would lose it.
		var declaredPrecision = declaration?.DecimalPlaces ?? entity.DecimalPlaces;

		var changed = !Equals(entity.Presentation, declaration?.Presentation)
			|| entity.DecimalPlaces != declaredPrecision
			|| !string.Equals(entity.Unit, declaration?.Unit, StringComparison.Ordinal)
			|| !string.Equals(entity.SemanticKind, declaration?.SemanticKind, StringComparison.Ordinal)
			|| entity.IsShareable != (declaration?.IsShareable ?? true)
			|| !AttributesEqual(entity.Attributes, declaration?.Attributes)
			|| !Equals(entity.Write, declaration?.Write)
			|| !ValueOptionsEqual(entity.ValueOptions, declaration?.ValueOptions)
			|| !string.Equals(entity.ValueOptionsSourceId, declaration?.ValueOptionsSourceId, StringComparison.Ordinal)
			|| entity.HasDynamicValueOptions != (declaration?.HasDynamicValueOptions ?? false);

		entity.Presentation = declaration?.Presentation;
		entity.DecimalPlaces = declaredPrecision;
		entity.Unit = declaration?.Unit;
		entity.SemanticKind = declaration?.SemanticKind;
		entity.IsShareable = declaration?.IsShareable ?? true;
		entity.Attributes = declaration?.Attributes;
		entity.Write = declaration?.Write;
		entity.ValueOptions = declaration?.ValueOptions;
		entity.ValueOptionsSourceId = declaration?.ValueOptionsSourceId;
		entity.HasDynamicValueOptions = declaration?.HasDynamicValueOptions ?? false;

		return changed;
	}

	private static bool ValueOptionsEqual(
		IReadOnlyList<ActionParameterOption>? left,
		IReadOnlyList<ActionParameterOption>? right)
	{
		if (left is null || right is null)
		{
			return ReferenceEquals(left, right);
		}

		return left.Count == right.Count
			&& left.Zip(right)
				.All(pair => string.Equals(pair.First.Value, pair.Second.Value, StringComparison.Ordinal)
					&& pair.First.Label.Equals(pair.Second.Label));
	}

	private static bool AttributesEqual(
		IReadOnlyDictionary<string, string>? left,
		IReadOnlyDictionary<string, string>? right)
	{
		if (ReferenceEquals(left, right))
		{
			return true;
		}

		if (left is null || right is null || left.Count != right.Count)
		{
			return false;
		}

		foreach (var entry in left)
		{
			if (!right.TryGetValue(entry.Key, out var other)
				|| !string.Equals(entry.Value, other, StringComparison.Ordinal))
			{
				return false;
			}
		}

		return true;
	}
}

using MacroDeck.Localization;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Application.Reset;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages;
using MacroDeckHost.Application.Ui.Transport.Messages.Security;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Ui.Handlers;

public sealed class GetKeyRingStatusRequestMessageHandler
	: IUiTransportMessageHandler<GetKeyRingStatusRequest, GetKeyRingStatusResponse>
{
	private readonly IKeyRingProtectionService _keyRing;
	private readonly IApplicationRestartService _restart;
	private readonly IInstallationResetService _reset;
	private readonly HostSession _session;

	public GetKeyRingStatusRequestMessageHandler(
		IKeyRingProtectionService keyRing,
		IApplicationRestartService restart,
		IInstallationResetService reset,
		HostSession session)
	{
		_keyRing = keyRing;
		_restart = restart;
		_reset = reset;
		_session = session;
	}

	public ValueTask<GetKeyRingStatusResponse> Handle(
		GetKeyRingStatusRequest request,
		CancellationToken cancellationToken)
	{
		var status = _keyRing.Status;
		var restart = _restart.Availability;

		return ValueTask.FromResult(new GetKeyRingStatusResponse
		{
			Locked = status.State == KeyRingProtectionState.Locked,
			LockReason = status.LockReason.ToString(),
			RestartSupported = restart.Supported,
			RestartUnsupportedReason = restart.Reason,
			ResetPending = _reset.Pending,
			ResetFailed = _session.ResetFailed
		});
	}
}

public sealed class UnlockKeyRingRequestMessageHandler
	: IUiTransportMessageHandler<UnlockKeyRingRequest, UnlockKeyRingResponse>
{
	private readonly IKeyRingProtectionService _keyRing;
	private readonly IApplicationRestartService _restart;
	private readonly IInstallationResetService _reset;

	public UnlockKeyRingRequestMessageHandler(
		IKeyRingProtectionService keyRing,
		IApplicationRestartService restart,
		IInstallationResetService reset)
	{
		_keyRing = keyRing;
		_restart = restart;
		_reset = reset;
	}

	public async ValueTask<UnlockKeyRingResponse> Handle(
		UnlockKeyRingRequest request,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);

		// Parsed through the format helpers rather than IBackupRecoveryKeyService, which reads the
		// database through the very protector that is unavailable while the ring is locked.
		if (!BackupRecoveryKeyFormat.TryParseExported(request.RecoveryKey, out var key))
		{
			return Failure(KeyRingDtoMapper.ToTransportError(KeyRingProtectionError.RecoveryKeyInvalid));
		}

		try
		{
			// Before the unlock: a pending reset that cannot be withdrawn would wipe what this opens.
			var withdrawn = await _reset.Withdraw(cancellationToken);
			if (!withdrawn.Success)
			{
				return Failure(KeyRingDtoMapper.ToTransportError(withdrawn.Error!.Value));
			}

			var result = await _keyRing.Unlock(key, cancellationToken);
			if (!result.Success)
			{
				return Failure(KeyRingDtoMapper.ToTransportError(result.Error!.Value));
			}
		}
		finally
		{
			System.Security.Cryptography.CryptographicOperations.ZeroMemory(key);
		}

		var restart = _restart.Availability;
		var requested = restart.Supported && _restart.Request("key-ring-unlock").Success;

		return new UnlockKeyRingResponse
		{
			Success = true,
			RestartRequested = requested,
			RestartSupported = restart.Supported,
			RestartUnsupportedReason = restart.Reason
		};
	}

	private UnlockKeyRingResponse Failure(TransportError error)
	{
		var restart = _restart.Availability;

		return new UnlockKeyRingResponse
		{
			Success = false,
			Error = error,
			RestartSupported = restart.Supported,
			RestartUnsupportedReason = restart.Reason
		};
	}
}

public sealed class RetryKeyRingKeystoreRequestMessageHandler
	: IUiTransportMessageHandler<RetryKeyRingKeystoreRequest, RetryKeyRingKeystoreResponse>
{
	private readonly IKeyRingProtectionService _keyRing;
	private readonly IApplicationRestartService _restart;
	private readonly IInstallationResetService _reset;

	public RetryKeyRingKeystoreRequestMessageHandler(
		IKeyRingProtectionService keyRing,
		IApplicationRestartService restart,
		IInstallationResetService reset)
	{
		_keyRing = keyRing;
		_restart = restart;
		_reset = reset;
	}

	public async ValueTask<RetryKeyRingKeystoreResponse> Handle(
		RetryKeyRingKeystoreRequest request,
		CancellationToken cancellationToken)
	{
		var restart = _restart.Availability;
		var withdrawn = await _reset.Withdraw(cancellationToken);
		if (!withdrawn.Success)
		{
			return new RetryKeyRingKeystoreResponse
			{
				Outcome = withdrawn.Error!.Value.ToString(),
				RestartSupported = restart.Supported,
				RestartUnsupportedReason = restart.Reason
			};
		}

		var outcome = await _keyRing.RetryKeystore(cancellationToken);
		var requested = outcome == KeyRingKeystoreRetryOutcome.Recovered
			&& restart.Supported
			&& _restart.Request("key-ring-keystore-retry").Success;

		return new RetryKeyRingKeystoreResponse
		{
			Outcome = outcome.ToString(),
			RestartRequested = requested,
			RestartSupported = restart.Supported,
			RestartUnsupportedReason = restart.Reason
		};
	}
}

public sealed class ResetInstallationRequestMessageHandler
	: IUiTransportMessageHandler<ResetInstallationRequest, ResetInstallationResponse>
{
	private readonly IInstallationResetService _reset;
	private readonly IApplicationRestartService _restart;

	public ResetInstallationRequestMessageHandler(IInstallationResetService reset, IApplicationRestartService restart)
	{
		_reset = reset;
		_restart = restart;
	}

	public async ValueTask<ResetInstallationResponse> Handle(
		ResetInstallationRequest request,
		CancellationToken cancellationToken)
	{
		var result = await _reset.Request(cancellationToken);
		var restart = _restart.Availability;

		return new ResetInstallationResponse
		{
			Success = result.Success,
			Error = result.Error is { } error ? KeyRingDtoMapper.ToTransportError(error) : null,
			RestartRequested = result.Success
				&& restart.Supported
				&& _restart.Request("installation-reset").Success,
			RestartSupported = restart.Supported,
			RestartUnsupportedReason = restart.Reason
		};
	}
}

public sealed class WithdrawInstallationResetRequestMessageHandler
	: IUiTransportMessageHandler<WithdrawInstallationResetRequest, WithdrawInstallationResetResponse>
{
	private readonly IInstallationResetService _reset;

	public WithdrawInstallationResetRequestMessageHandler(IInstallationResetService reset)
	{
		_reset = reset;
	}

	public async ValueTask<WithdrawInstallationResetResponse> Handle(
		WithdrawInstallationResetRequest request,
		CancellationToken cancellationToken)
	{
		var result = await _reset.Withdraw(cancellationToken);

		return new WithdrawInstallationResetResponse
		{
			Success = result.Success,
			Error = result.Error is { } error ? KeyRingDtoMapper.ToTransportError(error) : null
		};
	}
}

public sealed class GetKeyRingProtectionRequestMessageHandler
	: IUiTransportMessageHandler<GetKeyRingProtectionRequest, GetKeyRingProtectionResponse>
{
	private readonly IKeyRingProtectionService _keyRing;

	public GetKeyRingProtectionRequestMessageHandler(IKeyRingProtectionService keyRing)
	{
		_keyRing = keyRing;
	}

	public ValueTask<GetKeyRingProtectionResponse> Handle(
		GetKeyRingProtectionRequest request,
		CancellationToken cancellationToken)
	{
		var status = _keyRing.Status;

		return ValueTask.FromResult(new GetKeyRingProtectionResponse
		{
			State = status.State.ToString(),
			LockReason = status.LockReason.ToString(),
			UnprotectedReason = status.UnprotectedReason.ToString(),
			Backend = status.Backend.ToString(),
			BackendAvailable = status.BackendAvailable,
			BackendUnavailableReason = status.BackendUnavailableReason,
			KekId = status.KekId,
			EscrowWrapCount = status.EscrowWrapCount,
			RecoveryKeyExported = status.RecoveryKeyExported,
			MigrationPending = status.MigrationPending
		});
	}
}

public static class KeyRingDtoMapper
{
	public static TransportError ToTransportError(KeyRingProtectionError error)
	{
		return new TransportError
		{
			Code = error.ToString(),
			Message = DefaultMessage(error)
		};
	}

	public static TransportError ToTransportError(InstallationResetError error)
	{
		return new TransportError
		{
			Code = error.ToString(),
			Message = error == InstallationResetError.ResetPending
				? AppStrings.Errors.KeyRing.ResetNotWithdrawn()
				: AppStrings.Errors.KeyRing.ResetNotStored()
		};
	}

	private static LocalizedText DefaultMessage(KeyRingProtectionError error)
	{
		return error switch
		{
			KeyRingProtectionError.RecoveryKeyInvalid => AppStrings.Errors.KeyRing.RecoveryKeyInvalid(),
			KeyRingProtectionError.KeystoreUnavailable => AppStrings.Errors.KeyRing.KeystoreUnavailable(),
			KeyRingProtectionError.EscrowMissing => AppStrings.Errors.KeyRing.EscrowMissing(),
			KeyRingProtectionError.EscrowUnreadable => AppStrings.Errors.KeyRing.EscrowUnreadable(),
			_ => AppStrings.Errors.KeyRing.Locked()
		};
	}
}

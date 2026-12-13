using MacroDeckHost.Application.Integrations.ConfigFlow;
using MacroDeckHost.Application.Secrets.Approvals;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages;
using MacroDeckHost.Application.Ui.Transport.Messages.ConfigFlow;
using MacroDeck.Localization;
using MacroDeckHost.Localization;
using MacroDeck.Sdk.ConfigFlow;

namespace MacroDeckHost.Application.Ui.Handlers;

public class SubmitConfigFlowStepRequestMessageHandler
	: IUiTransportMessageHandler<SubmitConfigFlowStepRequest, SubmitConfigFlowStepResponse>,
		IUiTransportMessageHandler<RunConfigFlowActionRequest, SubmitConfigFlowStepResponse>
{
	private readonly IConfigFlowManager _manager;
	private readonly SecretWriteAuthority? _writeAuthority;

	public SubmitConfigFlowStepRequestMessageHandler(
		IConfigFlowManager manager,
		SecretWriteAuthority? writeAuthority = null)
	{
		_manager = manager;
		_writeAuthority = writeAuthority;
	}

	public async ValueTask<SubmitConfigFlowStepResponse> Handle(
		SubmitConfigFlowStepRequest request,
		CancellationToken cancellationToken)
	{
		if (!Guid.TryParse(request.FlowId, out var flowId))
		{
			return FlowNotFound();
		}

		var outcome = await _manager.SubmitAsync(flowId,
			request.StepId,
			request.Values,
			request.ClearedSecretFields,
			request.StepIndex,
			_writeAuthority?.Mode ?? SecretApprovalMode.Preserve,
			cancellationToken);

		return ToResponse(outcome);
	}

	public async ValueTask<SubmitConfigFlowStepResponse> Handle(
		RunConfigFlowActionRequest request,
		CancellationToken cancellationToken)
	{
		if (!Guid.TryParse(request.FlowId, out var flowId))
		{
			return FlowNotFound();
		}

		var outcome = await _manager.RunActionAsync(flowId,
			request.StepId,
			request.ActionId,
			request.Values,
			request.ClearedSecretFields,
			request.StepIndex,
			_writeAuthority?.Mode ?? SecretApprovalMode.Preserve,
			cancellationToken);

		return ToResponse(outcome);
	}

	private static SubmitConfigFlowStepResponse ToResponse(ConfigFlowSubmitOutcome outcome)
	{
		if (!outcome.FlowFound)
		{
			return FlowNotFound();
		}

		return new SubmitConfigFlowStepResponse
		{
			Kind = MapKind(outcome.Kind),
			Step = outcome.Step is null ? null : ConfigFlowStepMapper.Map(outcome.Step),
			Message = outcome.Message,
			FieldErrors = outcome.FieldErrors is null
				? null
				: new Dictionary<string, LocalizedText>(outcome.FieldErrors),
			EntryId = outcome.EntryId?.ToString(),
			ExternalUrl = outcome.ExternalUrl,
			ResumeStepId = outcome.ResumeStepId
		};
	}

	private static SubmitConfigFlowStepResponse FlowNotFound()
	{
		return new SubmitConfigFlowStepResponse
		{
			Kind = ConfigFlowOutcomeKind.Error,
			Error = new TransportError
			{
				Code = "FLOW_NOT_FOUND",
				Message = AppStrings.Errors.Config.FlowExpired()
			}
		};
	}

	private static ConfigFlowOutcomeKind MapKind(ConfigFlowResultKind kind)
	{
		return kind switch
		{
			ConfigFlowResultKind.Step => ConfigFlowOutcomeKind.Step,
			ConfigFlowResultKind.Error => ConfigFlowOutcomeKind.Error,
			ConfigFlowResultKind.Complete => ConfigFlowOutcomeKind.Complete,
			ConfigFlowResultKind.External => ConfigFlowOutcomeKind.External,
			_ => ConfigFlowOutcomeKind.Error
		};
	}
}

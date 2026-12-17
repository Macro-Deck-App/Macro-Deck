using System.Reflection;
using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Plugin.Protocol.Capabilities.AiAgents;
using MacroDeck.Plugin.Protocol.Serialization;

namespace MacroDeck.Plugin.Protocol.Tests.UnitTests.Capabilities;

[TestFixture]
public class AiAgentDtoSerializationTests
{
	[Test]
	public void A_session_and_a_request_need_only_the_fields_that_are_always_known()
	{
		var sessions = Read<AiAgentSessionsResult>(
			"""{"sessions":[{"id":"s1","title":"Fix the login page","status":"Running","future":1}]}""");
		var requests = Read<AiAgentRequestsResult>(
			"""{"requests":[{"id":"r1","kind":"Approval","title":"Run the tests?"}]}""");

		var session = sessions.Sessions.Single();
		var request = requests.Requests.Single();
		Assert.Multiple(() =>
		{
			Assert.That(session.AcceptsPrompts, Is.False);
			Assert.That(session.SupportedControls, Is.Null);
			Assert.That(session.Project, Is.Null);
			Assert.That(request.MinSelections, Is.EqualTo(1));
			Assert.That(request.MaxSelections, Is.Null);
			Assert.That(request.IsDismissible, Is.False);
			Assert.That(request.IsTruncated, Is.False);
			Assert.That(requests.Truncated, Is.False);
		});
	}

	[Test]
	public void A_usage_limit_round_trips_exact_amounts_and_leaves_unknown_ones_out()
	{
		var limit = new AiAgentUsageLimitDto
		{
			Id = "budget",
			Name = "Monthly budget",
			Unit = "currency",
			Currency = "EUR",
			Used = 12.34m,
			Limit = 50m,
			WindowSeconds = 18000
		};

		var json = JsonSerializer.SerializeToNode(limit, PluginProtocolJson.Options)!.AsObject();
		var actual = Read<AiAgentUsageLimitDto>(json.ToJsonString());

		Assert.Multiple(() =>
		{
			Assert.That(actual, Is.EqualTo(limit));
			Assert.That(json["usedPercent"], Is.Null);
			Assert.That(json["remaining"], Is.Null);
		});
	}

	[Test]
	public void An_answer_carries_its_kind_as_a_name()
	{
		var json = JsonSerializer.SerializeToNode(new AiAgentRespondArguments
				{
					RequestId = "r1",
					Kind = "Answer",
					SelectedOptionIds = ["once"]
				},
				PluginProtocolJson.Options)!
			.AsObject();

		Assert.Multiple(() =>
		{
			Assert.That(json["requestId"]!.GetValue<string>(), Is.EqualTo("r1"));
			Assert.That(json["kind"]!.GetValue<string>(), Is.EqualTo("Answer"));
			Assert.That(json["selectedOptionIds"]!.AsArray().Single()!.GetValue<string>(), Is.EqualTo("once"));
		});
	}

	[Test]
	public void A_text_for_the_user_keeps_its_localization_reference()
	{
		var message = LocalizedText.FromLocalized(
			new LocalizedString(new LocalizationKey("com.example.agent", "Rejected")));
		var result = new AiAgentCommandResultDto { Status = "Rejected", Message = message };

		var actual = Read<AiAgentCommandResultDto>(JsonSerializer.Serialize(result, PluginProtocolJson.Options));

		Assert.That(actual.Message, Is.EqualTo(message));
	}

	[Test]
	public void No_ai_agent_dto_exposes_an_enum_typed_property()
	{
		var enumProperties = typeof(AiAgentSessionsResult).Assembly.GetTypes()
			.Where(type => type.IsPublic && type.Namespace == typeof(AiAgentSessionsResult).Namespace)
			.SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
			.Where(property => (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType).IsEnum)
			.Select(property => $"{property.DeclaringType!.Name}.{property.Name}");

		Assert.That(enumProperties, Is.Empty);
	}

	private static T Read<T>(string json)
	{
		return JsonSerializer.Deserialize<T>(json, PluginProtocolJson.Options)!;
	}
}

using System.Net;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubNotificationsWidgetTests
{
	private GitHubWidgetBench _bench = null!;

	[SetUp]
	public void SetUp()
	{
		_bench = new GitHubWidgetBench();
		_bench.Http.Respond = _ => GitHubHttpHandler.Json(HttpStatusCode.ResetContent, "{}");
	}

	[Test]
	public async Task The_widget_asks_for_the_unread_notifications_of_the_chosen_repository()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			repository = "https://github.com/octocat/hello-world"
		});
		var demand = _bench.Demand();

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.Notifications));
			Assert.That(demand.Params.Repository, Is.EqualTo("octocat/hello-world"));
			Assert.That(demand.Params.All, Is.False);
		});
	}

	[Test]
	public async Task Data_shows_the_unread_count_when_small_and_the_threads_when_large()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(),
			Notifications(Thread("1", "Fix login", "mention"),
				Thread("2", "Release v2", "subscribed"),
				Thread("3", "Old news", "comment") with { Unread = false }));
		var root = GitHubWidgetBench.Root(session);
		var large = CalendarTree.Texts(CalendarTree.Get(root, "large"));

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("2"));
			Assert.That(large, Does.Contain("Fix login"));
			Assert.That(large, Does.Contain("Mention"));
			Assert.That(large, Does.Not.Contain("Old news"));
			Assert.That(large, Does.Contain("Mark all as read"));
		});
	}

	[Test]
	public async Task A_reason_filter_keeps_only_matching_threads()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			reasons = new[] { "review_requested" }
		});

		_bench.Publish(_bench.Demand(),
			Notifications(Thread("1", "Review me", "review_requested"), Thread("2", "Watching", "subscribed")));
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("1"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Not.Contain("Watching"));
		});
	}

	[Test]
	public async Task No_unread_notifications_show_zero_and_an_empty_message()
	{
		await using var session = await OpenAsync();

		_bench.Publish(_bench.Demand(), Notifications());
		var root = GitHubWidgetBench.Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "small")), Does.Contain("0"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("No unread notifications"));
		});
	}

	[Test]
	public async Task A_fine_grained_token_explains_that_notifications_are_unavailable()
	{
		await using var session = await OpenAsync();

		_bench.Fail(_bench.Demand(), GitHubFailureKind.FeatureUnavailable);

		Assert.That(CalendarTree.Texts(GitHubWidgetBench.Root(session)),
			Does.Contain("This is not available with a fine-grained token. "
				+ "Use a classic token or sign in with GitHub."));
	}

	[Test]
	public async Task Pressing_a_thread_opens_its_page_and_marks_it_read()
	{
		await using var session = await OpenAsync();
		var demand = _bench.Demand();
		_bench.Publish(demand, Notifications(Thread("42", "Fix login", "mention")));

		var row = CalendarTree.Flatten(CalendarTree.Get(GitHubWidgetBench.Root(session), "large"))
			.First(node => CalendarTree.IsPressable(node) && CalendarTree.Texts(node).Contains("Fix login"));
		CalendarTree.Press(session, row);
		await CalendarTree.WaitForAsync(() => !_bench.Refreshes.IsEmpty, "the thread was not marked read");
		await CalendarTree.WaitForAsync(() => !_bench.Browser.Opened.IsEmpty, "nothing was opened");

		Assert.Multiple(() =>
		{
			Assert.That(_bench.Browser.Opened.Single().AbsoluteUri,
				Is.EqualTo("https://github.com/octocat/hello-world/issues/42"));
			Assert.That(_bench.Http.Requests.Single().Method, Is.EqualTo(HttpMethod.Patch));
			Assert.That(_bench.Http.Requests.Single().Path, Is.EqualTo("/notifications/threads/42"));
			Assert.That(_bench.Refreshes.Single().Demand, Is.EqualTo(demand));
		});
	}

	[Test]
	public async Task Mark_all_as_read_marks_every_shown_thread_and_nothing_else()
	{
		await using var session = await OpenAsync(new
		{
			account = GitHubWidgetBench.WorkId,
			reasons = new[] { "mention" }
		});
		_bench.Publish(_bench.Demand(),
			Notifications(Thread("1", "First", "mention"),
				Thread("2", "Second", "mention"),
				Thread("3", "Hidden", "subscribed")));

		var large = CalendarTree.Get(GitHubWidgetBench.Root(session), "large");
		CalendarTree.Press(session, CalendarTree.Get(large, "markAll"));
		await CalendarTree.WaitForAsync(() => !_bench.Refreshes.IsEmpty, "the threads were not marked read");

		Assert.That(_bench.Http.Requests.Select(request => request.Path),
			Is.EquivalentTo(new[] { "/notifications/threads/1", "/notifications/threads/2" }));
	}

	[TestCase("large")]
	[TestCase("tall")]
	public async Task Mark_all_as_read_is_named_in_every_header_layout(string tier)
	{
		await using var session = await OpenAsync();
		_bench.Publish(_bench.Demand(), Notifications(Thread("1", "First", "mention")));

		var header = CalendarTree.Get(CalendarTree.Get(GitHubWidgetBench.Root(session), tier), "top");
		var beside = CalendarTree.Get(CalendarTree.Get(header, "beside"), "markAll");
		var below = CalendarTree.Get(CalendarTree.Get(header, "below"), "markAll");
		var compact = CalendarTree.Get(CalendarTree.Get(header, "compact"), "markAll");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(beside), Is.EqualTo(new[] { "Mark all as read" }));
			Assert.That(CalendarTree.Texts(below), Is.EqualTo(new[] { "Mark all as read" }));
			Assert.That(CalendarTree.Texts(compact), Is.Empty);
			Assert.That(AccessibilityLabel(compact), Is.EqualTo("Mark all as read"));
		});
	}

	[Test]
	public async Task The_compact_mark_all_marks_every_shown_thread()
	{
		await using var session = await OpenAsync();
		_bench.Publish(_bench.Demand(),
			Notifications(Thread("1", "First", "mention"), Thread("2", "Second", "comment")));

		var tall = CalendarTree.Get(GitHubWidgetBench.Root(session), "tall");
		CalendarTree.Press(session, CalendarTree.Get(CalendarTree.Get(tall, "compact"), "markAll"));
		await CalendarTree.WaitForAsync(() => !_bench.Refreshes.IsEmpty, "the threads were not marked read");

		Assert.That(_bench.Http.Requests.Select(request => request.Path),
			Is.EquivalentTo(new[] { "/notifications/threads/1", "/notifications/threads/2" }));
	}

	private static string? AccessibilityLabel(UiNode node)
	{
		return node.Properties.TryGetValue(UiComponentProperties.Modifiers, out var modifiers)
			&& modifiers.TryGetProperty(UiComponentModifiers.AccessibilityLabel, out var label)
				? CalendarTree.Resolve(CalendarTree.Read(label))
				: null;
	}

	private static GitHubNotifications Notifications(params GitHubNotification[] items)
	{
		return new GitHubNotifications(GitHubList.From(items));
	}

	private static GitHubNotification Thread(string id, string title, string reason)
	{
		return new GitHubNotification
		{
			Id = id,
			Repository = "octocat/hello-world",
			Title = title,
			SubjectType = "Issue",
			Reason = reason,
			Unread = true,
			SubjectApiUrl = "https://api.github.com/repos/octocat/hello-world/issues/" + id,
			Url = "https://github.com/octocat/hello-world/issues/" + id
		};
	}

	private Task<IUiSession> OpenAsync(object? data = null)
	{
		return _bench.OpenAsync(GitHubNotificationsWidget.Id, data ?? new { account = GitHubWidgetBench.WorkId });
	}
}

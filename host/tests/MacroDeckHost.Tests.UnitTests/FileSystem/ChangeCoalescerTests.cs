using MacroDeckHost.Integrations.FileSystem.Events;

namespace MacroDeckHost.Tests.UnitTests.FileSystem;

[TestFixture]
internal sealed class ChangeCoalescerTests
{
	[Test]
	public void A_new_file_that_is_still_being_written_is_reported_once_as_created()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Created("/r/clip.mkv", false);
		coalescer.Modified("/r/clip.mkv", false);
		coalescer.Modified("/r/clip.mkv", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Created, "/r/clip.mkv", null, false) }));
	}

	[Test]
	public void A_new_file_reported_as_changed_before_created_is_still_created()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Modified("/r/clip.mkv", false);
		coalescer.Created("/r/clip.mkv", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Created, "/r/clip.mkv", null, false) }));
	}

	[Test]
	public void Repeated_writes_to_an_existing_file_are_one_modification()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Modified("/r/log.txt", false);
		coalescer.Modified("/r/log.txt", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Modified, "/r/log.txt", null, false) }));
	}

	[Test]
	public void A_file_created_and_deleted_within_the_window_is_not_reported()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Created("/r/tmp.part", false);
		coalescer.Deleted("/r/tmp.part");

		Assert.That(coalescer.Drain(), Is.Empty);
	}

	[Test]
	public void A_file_replaced_by_delete_and_create_is_a_modification()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Deleted("/r/config.json");
		coalescer.Created("/r/config.json", false);

		Assert.That(coalescer.Drain().Single().Kind, Is.EqualTo(ChangeKind.Modified));
	}

	[Test]
	public void A_temporary_file_renamed_into_place_is_reported_as_created_under_its_final_name()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Created("/r/doc.tmp", false);
		coalescer.Renamed("/r/doc.tmp", "/r/doc.txt", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Created, "/r/doc.txt", null, false) }));
	}

	[Test]
	public void A_file_written_under_a_temporary_name_that_is_already_gone_is_created_under_its_final_name()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.CreatedButGone("/r/new.json.tmp");
		coalescer.Renamed("/r/new.json.tmp", "/r/new.json", false, true);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Created, "/r/new.json", null, false) }));
	}

	[Test]
	public void An_older_file_renamed_after_a_stale_created_report_is_still_renamed()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.CreatedButGone("/r/notes.txt");
		coalescer.Renamed("/r/notes.txt", "/r/renamed.txt", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Renamed, "/r/renamed.txt", "/r/notes.txt", false) }));
	}

	[Test]
	public void Chained_renames_report_the_original_and_the_final_name()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Renamed("/r/a.txt", "/r/b.txt", false);
		coalescer.Renamed("/r/b.txt", "/r/c.txt", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Renamed, "/r/c.txt", "/r/a.txt", false) }));
	}

	[Test]
	public void Changes_to_a_folder_entry_itself_are_ignored_and_order_is_kept()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Created("/r/b.txt", false);
		coalescer.Modified("/r/sub", true);
		coalescer.Deleted("/r/a.txt");

		Assert.That(coalescer.Drain().Select(change => change.Path), Is.EqualTo(new[] { "/r/b.txt", "/r/a.txt" }));
	}

	[Test]
	public void A_safe_write_that_swaps_in_a_temporary_file_is_one_modification()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Created("/r/a.txt.tmp", false);
		coalescer.Renamed("/r/a.txt", "/r/a.txt~", false);
		coalescer.Renamed("/r/a.txt.tmp", "/r/a.txt", false);
		coalescer.Deleted("/r/a.txt~");

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Modified, "/r/a.txt", null, false) }));
	}

	[Test]
	public void A_file_deleted_and_replaced_by_a_renamed_temporary_file_is_one_modification()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Created("/r/b.txt.tmp", false);
		coalescer.Deleted("/r/b.txt");
		coalescer.Renamed("/r/b.txt.tmp", "/r/b.txt", false);

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Modified, "/r/b.txt", null, false) }));
	}

	[Test]
	public void A_renamed_file_that_is_then_deleted_is_reported_as_deleted_under_its_original_name()
	{
		var coalescer = new ChangeCoalescer();

		coalescer.Renamed("/r/a.txt", "/r/b.txt", false);
		coalescer.Deleted("/r/b.txt");

		Assert.That(coalescer.Drain(),
			Is.EqualTo(new[] { new FileChange(ChangeKind.Deleted, "/r/a.txt", null, null) }));
	}
}

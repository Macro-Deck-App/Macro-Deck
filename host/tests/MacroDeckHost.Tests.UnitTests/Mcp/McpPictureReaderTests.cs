using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Infrastructure.Mcp;

namespace MacroDeckHost.Tests.UnitTests.Mcp;

public class McpPictureReaderTests
{
	[Test]
	public async Task A_picture_that_takes_too_long_is_refused_and_holds_back_the_next_one_until_it_ends()
	{
		using var finish = new ManualResetEventSlim();
		var running = 0;
		var most = 0;
		using var reader = new McpPictureReader(TimeProvider.System,
			TimeSpan.FromMilliseconds(200),
			content =>
			{
				most = Math.Max(most, Interlocked.Increment(ref running));
				if (content[0] == 1)
				{
					finish.Wait();
				}

				Interlocked.Decrement(ref running);
				return null;
			});

		var slow = await reader.Check(new byte[] { 1 }, CancellationToken.None);
		var queued = await reader.Check(new byte[] { 2 }, CancellationToken.None);
		finish.Set();
		Assert.That(async () => await reader.Check(new byte[] { 2 }, CancellationToken.None),
			Is.Null.After(5000, 50));

		await Assert.MultipleAsync(() =>
		{
			Assert.That(slow, Is.EqualTo(McpPictureProblem.TooSlow));
			Assert.That(queued, Is.EqualTo(McpPictureProblem.TooSlow));
			Assert.That(most, Is.EqualTo(1));
			return Task.CompletedTask;
		});
	}
}

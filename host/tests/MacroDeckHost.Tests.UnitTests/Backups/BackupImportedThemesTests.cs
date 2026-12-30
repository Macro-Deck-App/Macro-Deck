using MacroDeckHost.Application.Backups;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Tests.UnitTests.Backups;

[TestFixture]
public class BackupImportedThemesTests
{
	[Test]
	public void Imported_themes_travel_with_the_setting_that_selects_them()
	{
		Assert.That(BackupComponentGroups.Owner("data/themes/mine.json"), Is.EqualTo(BackupComponentGroup.AppSettings));
	}
}

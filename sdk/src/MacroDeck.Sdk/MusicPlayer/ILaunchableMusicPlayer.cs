namespace MacroDeck.Sdk.MusicPlayer;

/// <summary>
/// Optional capability of a music player that can start the app behind it when the app is closed, for
/// example a desktop player the provider knows how to open. Only the Start and play action
/// (<see cref="Actions.MusicPlayerActions.LaunchAndPlay"/>) uses it; discovered through interface casting
/// like the other player capabilities. A player that does not implement it is never asked to start anything.
/// </summary>
public interface ILaunchableMusicPlayer : IMusicPlayer
{
	/// <summary>
	/// Starts the player's app if it is closed and returns once the player accepts commands. Returns at once
	/// when it already does.
	/// </summary>
	/// <remarks>
	/// Throw when the app could not be started or did not become ready; the action then reports a failure and
	/// sends no Play. Let <see cref="OperationCanceledException"/> propagate. Never start the app from
	/// <see cref="IMusicPlayer.PlayAsync"/> or <see cref="IMusicPlayer.TogglePlayPauseAsync"/>: those run for
	/// actions and widget buttons that declare no program start.
	/// </remarks>
	Task LaunchAsync(CancellationToken cancellationToken = default);
}

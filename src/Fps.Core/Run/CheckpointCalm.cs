namespace Fps.Core.Run;

/// <summary>
/// ENC-08, DEC-099. A checkpoint restores exact health, so one taken beside an awake pack is a loop the
/// player cannot leave. It waits until nothing awake can get at them, and saves a moment later.
/// </summary>
public sealed class CheckpointCalm
{
    /// <summary>Long enough for shots already in the air to land.</summary>
    public const float SettleSeconds = 0.75f;
    public const float CloseYards = 14f, SightYards = 45f, FloorYards = 6f;

    private float _calm;

    /// <summary>An awake enemy threatens the save when it is close on this floor, or anywhere in sight.
    /// One left behind on another floor or lost behind walls does not hold the save back.</summary>
    public static bool Threatens(bool awake, float distance, float height, bool sees) =>
        awake && (sees ? distance <= SightYards : distance <= CloseYards && MathF.Abs(height) <= FloorYards);

    public bool Settled => _calm >= SettleSeconds - 1e-4f;

    public void Tick(bool threatened, float dt) => _calm = threatened ? 0f : MathF.Min(SettleSeconds, _calm + dt);
    public void Reset() => _calm = 0f;
}

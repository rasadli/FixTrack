namespace FixTrack.Application.Security;

public sealed class FailedSignInOptions
{
    public const string SectionName = "Security:FailedSignIns";

    public int Threshold { get; set; } = 10;

    public int WindowMinutes { get; set; } = 5;
}

namespace MotionSickness.Common;

internal sealed record WindowChoice(IntPtr Handle, string Title)
{
    public override string ToString() => Title;
}

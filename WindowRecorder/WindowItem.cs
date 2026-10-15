namespace WindowRecorder;

internal sealed record WindowItem(IntPtr Handle, string Title)
{
    public override string ToString() => Title;
}

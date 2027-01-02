using Avalonia.Threading;

namespace RDCore.Forms.Avalonia.Rendering;

// Work posted at a priority below the input's, which its owner can let go of before its turn comes. A program that runs without DoEvents leaves the post
// waiting, and a post that held a closed window would keep it for that long.
internal sealed class WaitingPost
{
    private Action? work;

    private WaitingPost(Action work) => this.work = work;

    public static WaitingPost Background(Action work)
    {
        var post = new WaitingPost(work);
        Dispatcher.UIThread.Post(() => post.work?.Invoke(), DispatcherPriority.Background);
        return post;
    }

    // The work is not done, and what it holds is held no more.
    public void LetGo() => work = null;
}

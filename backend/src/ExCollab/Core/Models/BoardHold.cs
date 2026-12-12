namespace ExCollab.Core.Models;

// keeps a board out of memory until it is disposed; opening it waits meanwhile
public sealed class BoardHold(Action release) : IDisposable
{
    public void Dispose() => release();
}

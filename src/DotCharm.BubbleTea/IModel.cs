namespace DotCharm.BubbleTea;

/// <summary>
/// Represents an asynchronous command that performs I/O or work and optionally returns a message.
/// </summary>
public delegate IMsg? Cmd();

/// <summary>
/// Represents an asynchronous task-based command that performs I/O or work and optionally returns a message.
/// </summary>
public delegate Task<IMsg?> AsyncCmd(CancellationToken cancellationToken);

/// <summary>
/// Contains the program's state and Elm-architecture update/view functions.
/// </summary>
public interface IModel
{
    /// <summary>
    /// Called once when the program starts. Returns an optional initial command.
    /// </summary>
    Cmd? Init();

    /// <summary>
    /// Called when a message is received. Returns the updated model and an optional command.
    /// </summary>
    (IModel Model, Cmd? Command) Update(IMsg msg);

    /// <summary>
    /// Renders the program's UI as a declarative <see cref="View"/>.
    /// </summary>
    View View();
}

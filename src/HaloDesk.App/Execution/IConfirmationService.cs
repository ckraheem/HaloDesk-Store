using HaloDesk.Core.Actions;

namespace HaloDesk.App.Execution;

/// <summary>Asks the user before a side-effecting action runs.</summary>
internal interface IConfirmationService
{
    /// <summary>Shows the prompt and waits for the answer. Call on the UI thread.</summary>
    /// <param name="prompt">What to ask.</param>
    /// <returns><see langword="true"/> if the user chose to run it.</returns>
    Task<bool> ConfirmAsync(ConfirmationPrompt prompt);
}

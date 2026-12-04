using System.Collections.Generic;

namespace WeirdWar.Screen
{
    /// <summary>
    /// What the side panel shows while a Card is played or a Brigade resupplied (SCR-006). Every figure is the core's
    /// (SCR-001).
    /// </summary>
    public sealed class CardPanel
    {
        public CardPanel(string title, IReadOnlyList<string> lines, IReadOnlyList<string> choices, int? amount, string? confirm)
        {
            Title = title;
            Lines = lines;
            Choices = choices;
            Amount = amount;
            ConfirmText = confirm;
        }

        public string Title { get; }
        public IReadOnlyList<string> Lines { get; }
        /// <summary>The targets that share the clicked hex, to pick between.</summary>
        public IReadOnlyList<string> Choices { get; }
        /// <summary>The SP picked, when there is an amount to pick.</summary>
        public int? Amount { get; }
        /// <summary>The words of the button that sends the command, or null while a target is awaited.</summary>
        public string? ConfirmText { get; }
    }
}

using Microsoft.AspNetCore.Components;
using kisatsingen.Services.Chat;

namespace kisatsingen.Components.Chat;

public partial class ReasoningBlock : ComponentBase
{
    // Off: the model's notes to itself are not written for the user. Set to true
    // to show them in the chat again if needed.
    private static bool ShouldShowFinishedReasoning => false;

    [Parameter, EditorRequired] public required ReasoningSegment Segment { get; set; }

    [Parameter] public bool IsRunning { get; set; }
}

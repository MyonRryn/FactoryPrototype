using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(MoteSurface))]
public sealed class MoteButton : Button
{
    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        var surface = GetComponent<MoteSurface>();
        if (surface)
            surface.SetInteraction(state == SelectionState.Highlighted || state == SelectionState.Selected,
                state == SelectionState.Pressed, state == SelectionState.Disabled);
    }

    // Persistent selection is separate from keyboard focus.
    public void SetSelected(bool value) => GetComponent<MoteSurface>().SetSelected(value);
}

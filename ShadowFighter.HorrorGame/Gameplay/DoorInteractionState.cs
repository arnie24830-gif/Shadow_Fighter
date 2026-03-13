namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class DoorInteractionState
{
    public bool IsOpen { get; private set; }
    public bool IsLocked { get; private set; }

    public void SetLocked(bool locked)
    {
        IsLocked = locked;
        if (locked) IsOpen = false;
    }

    /// <summary>Unlocks the door (but does not open it).</summary>
    public void Unlock()
    {
        IsLocked = false;
    }

    public void Toggle()
    {
        if (IsLocked) return;
        IsOpen = !IsOpen;
    }

    public void ResetClosed()
    {
        IsOpen = false;
    }
}

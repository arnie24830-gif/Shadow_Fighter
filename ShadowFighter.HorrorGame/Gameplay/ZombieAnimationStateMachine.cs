namespace ShadowFighter.HorrorGame.Gameplay;

public sealed class ZombieAnimationStateMachine
{
    private readonly Dictionary<ZombieAnimState, string[]> _clipMap = new()
    {
        [ZombieAnimState.Idle] = ["zombie idle"],
        [ZombieAnimState.Walk] = ["zombie walk", "zombie run"],
        [ZombieAnimState.Attack] = ["zombie attack", "zombie biting", "zombie neck bite"],
        [ZombieAnimState.Hit] = ["Standing React Small From Front", "Standing React Large From Front", "zombie scream"],
        [ZombieAnimState.Death] = ["zombie death", "zombie dying"]
    };

    private readonly Random _rng = new(1337);
    private float _transitionLockTimer;

    public ZombieAnimState CurrentState { get; private set; } = ZombieAnimState.Idle;

    public string CurrentClip { get; private set; } = "zombie idle";

    public float StateTime { get; private set; }

    public void Tick(float dt)
    {
        StateTime += dt;
        _transitionLockTimer = MathF.Max(0f, _transitionLockTimer - dt);
    }

    public void TransitionTo(ZombieAnimState state, float lockDuration = 0f, bool force = false)
    {
        if (!force)
        {
            if (_transitionLockTimer > 0f && state != CurrentState)
            {
                return;
            }

            if (state == CurrentState)
            {
                return;
            }
        }

        CurrentState = state;
        StateTime = 0f;
        _transitionLockTimer = MathF.Max(0f, lockDuration);
        CurrentClip = PickClip(state);
    }

    private string PickClip(ZombieAnimState state)
    {
        if (!_clipMap.TryGetValue(state, out var clips) || clips.Length == 0)
        {
            return "zombie idle";
        }

        if (clips.Length == 1)
        {
            return clips[0];
        }

        return clips[_rng.Next(clips.Length)];
    }
}

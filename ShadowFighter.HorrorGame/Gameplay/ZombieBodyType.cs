namespace ShadowFighter.HorrorGame.Gameplay;

/// <summary>
/// Body-shape archetype assigned randomly at spawn.
/// Independent of <see cref="ZombieVariant"/> (any variant can be any body type).
/// Controls silhouette proportions and visual style in DrawZombieCharacter.
/// </summary>
public enum ZombieBodyType
{
    Man,
    Woman,
    OldMan,
    OldWoman,
    Child,
}

// Screen plumbing shared by the menu system (the milestone-1 title / pause screens and the old fly-by backdrop were replaced by UI/Menus/*).
namespace DriftwoodGP.UI
{
    /// <summary>Optional: screens that want a per-frame callback while no race is running (keyboard / gamepad handling).</summary>
    public interface IUpdatableScreen { void Update(Game game, float dt); }
}

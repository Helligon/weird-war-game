using WeirdWar.Core.Simulation;

namespace WeirdWar.Screen
{
    /// <summary>The side panel for a selected HQ or FOB (SCR-004), from the side's own view.</summary>
    public sealed class BasePanel
    {
        private BasePanel(string title, bool own, int? health, int? maxHealth)
        {
            Title = title;
            Own = own;
            Health = health;
            MaxHealth = maxHealth;
        }

        /// <summary>"HQ" or "FOB" for the side's own, "ENEMY HQ" or "ENEMY FOB" for another's.</summary>
        public string Title { get; }
        public bool Own { get; }
        /// <summary>Null when the view gives none, as for a base not in sight now.</summary>
        public int? Health { get; }
        public int? MaxHealth { get; }
        public string HealthText => Health == null ? "HEALTH NOT IN SIGHT" : "HEALTH " + Health + "/" + MaxHealth;

        public static BasePanel For(ViewLocation location, bool own) => new BasePanel(
            (own ? "" : "ENEMY ") + MapModel.ShortName(location.Type), own, location.Health, location.MaxHealth);
    }
}

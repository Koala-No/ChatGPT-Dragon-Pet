namespace BailongPet;

internal sealed partial class Companion
{
    private readonly UsageMonitor usage = new();
    private UsageBadge? badge;

    private void ApplyUsage()
    {
        usage.Configure(prefs.ShowCodex, prefs.ShowDeepSeek);
        UpdateBadge();
        Remember();
    }

    private void OnUsageChanged()
    {
        settings?.RefreshUsage();
        UpdateBadge();
    }

    private void UpdateBadge()
    {
        if (!Visible || !placed || !prefs.ShowBadge || circuit != null || motion.Walking || dragging ||
            cel.Row == (int)Act.Jump || (usage.Codex.Summary.Length == 0 && usage.DeepSeek.Summary.Length == 0))
        {
            badge?.Hide();
            return;
        }
        badge ??= new UsageBadge();
        badge.UpdateFor(this,corner,prefs.Seated,layer.Depth,usage.Codex.Summary,usage.DeepSeek.Summary);
    }
}

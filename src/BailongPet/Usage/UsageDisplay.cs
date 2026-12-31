namespace BailongPet;

internal sealed partial class Companion
{
    private readonly UsageMonitor usage = new();
    private UsageBadge? badge;
    private bool usageSavePending;

    private bool ConfigureUsage() => usage.Configure(prefs.ShowCodex, prefs.ShowDeepSeek, prefs.ShowAntigravity);

    private void ApplyUsage()
    {
        if (!ConfigureUsage()) UpdateBadge();
        if (usageSavePending) return;
        usageSavePending = true;
        BeginInvoke(() =>
        {
            usageSavePending = false;
            prefs.Save(settingsPath);
        });
    }

    private void OnUsageChanged()
    {
        settings?.RefreshUsage();
        UpdateBadge();
    }

    private void UpdateBadge()
    {
        UpdateUsageBadge();
        UpdateMessenger();
    }

    private void UpdateUsageBadge()
    {
        if (!Visible || !placed || !prefs.ShowBadge || circuit != null || motion.Walking || dragging ||
            cel.Row == (int)Act.Jump || (usage.Codex.Summary.Length == 0 && usage.DeepSeek.Summary.Length == 0 &&
                usage.Antigravity.Summary.Length == 0) || layer.Crown is not int crown)
        {
            badge?.Hide();
            return;
        }
        badge ??= new UsageBadge();
        int center = Reactions.Eyes(prefs.Character, ClientSize, Pose, layer.Depth, prefs.Original).X;
        badge.UpdateFor(this, new Point(center, crown), usage.Codex.Summary, usage.DeepSeek.Summary,
            usage.Antigravity.Summary);
    }
}

using System;

namespace LeosDreamHome
{
    public enum CampaignMinigame
    {
        BlockBlast,
        MemoryMatch,
        Solitaire
    }

    // One deterministic rotation for the entire saved campaign (all homes).
    public static class MinigameRotation
    {
        public static CampaignMinigame ForLevel(int level)
        {
            return (CampaignMinigame)((Math.Max(1, level) - 1) % 3);
        }

        public static string DisplayName(CampaignMinigame kind)
        {
            switch (kind)
            {
                case CampaignMinigame.BlockBlast: return "Block Blast";
                case CampaignMinigame.MemoryMatch: return "Memory Match";
                case CampaignMinigame.Solitaire: return "Solitaire";
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }
    }

    // Pure rules for an active campaign attempt. The UI owns exactly one
    // instance. Controllers report success; only the UI changes saved progress.
    public sealed class MinigameRun
    {
        public bool Active { get; private set; }
        public bool Completed { get; private set; }
        public int Level { get; private set; }
        public CampaignMinigame Kind { get; private set; }

        public bool TryStart(int level)
        {
            if (Active || level <= 0) return false;
            Active = true;
            Completed = false;
            Level = level;
            Kind = MinigameRotation.ForLevel(level);
            return true;
        }

        public bool TryComplete(CampaignMinigame kind, int savedLevel, int reward)
        {
            if (!Active || Completed || kind != Kind || savedLevel != Level || reward < 0)
                return false;
            // Lock before handing control to the actual save/reward call.
            Completed = true;
            return true;
        }

        public bool TryClose(CampaignMinigame kind)
        {
            if (!Active || kind != Kind) return false;
            Active = false;
            // Retain Completed/Level until next TryStart for inspection.
            return true;
        }
    }
}

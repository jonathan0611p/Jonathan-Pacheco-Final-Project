using System;
using System.Collections.Generic;
using UnityEngine;

namespace LeosDreamHome
{
    public enum RoomType { LivingRoom = 0, Kitchen = 1, Bedroom = 2, Studio = 3 }
    public enum FurnitureTier { Thrifted = 1, ModernCozy = 2, DesignerLuxury = 3, GoldenVIP = 4 }
    public enum FurnitureSlotType { Seating, Centerpiece, Decor, Lighting }
    public enum EmojiSuit { None = 0, Sofa = 1, Plant = 2, Coffee = 3, Art = 4, Key = 5, Box = 6, House = 7 }

    [Serializable]
    public class RoomDefinition
    {
        public RoomType roomType;
        public string displayName;
        public int unlockLevel;
        public Color wallColor;
        public Color floorColor;
        public Vector2 worldCenter;
    }

    [Serializable]
    public class FurnitureDefinition
    {
        public string id;
        public string name;
        public RoomType room;
        public FurnitureSlotType slot;
        public FurnitureTier tier;
        public int cost;
        public int stylePoints;
        public Color primaryColor;
        public Color accentColor;
        public Vector2 localOffset;
        public Vector2 size;
    }

    [Serializable]
    public class BlockShapeDefinition
    {
        public string name;
        public Color color;
        public Vector2Int[] offsets;

        public BlockShapeDefinition(string name, Color color, params Vector2Int[] offsets)
        {
            this.name = name;
            this.color = color;
            this.offsets = offsets;
        }
    }

    [Serializable]
    public class EquippedSlotRecord
    {
        public string slotKey;
        public string furnitureId;
    }

    [Serializable]
    public class PlayerSaveData
    {
        public int home;
        public int arrivalLevel = 1;
        public int priorStyle;
        public bool finished;
        public List<string> completedHomes = new List<string>();
        public int coins = 250;
        public int currentLevel = 1;
        public List<int> unlockedRoomIndices = new List<int> { 0 };
        public List<string> ownedFurnitureIds = new List<string>();
        public List<EquippedSlotRecord> equippedSlots = new List<EquippedSlotRecord>();
    }

    public static class EmojiHelper
    {
        public static string GetSymbol(EmojiSuit suit)
        {
            switch (suit)
            {
                case EmojiSuit.Sofa:   return "SOFA";
                case EmojiSuit.Plant:  return "LEAF";
                case EmojiSuit.Coffee: return "CAFE";
                case EmojiSuit.Art:    return "ART";
                case EmojiSuit.Key:    return "KEY";
                case EmojiSuit.Box:    return "BOX";
                case EmojiSuit.House:  return "HOME";
                default:               return "";
            }
        }

        public static string GetGlyph(EmojiSuit suit)
        {
            // Uses clean Unicode symbols supported by standard fonts + crisp badge colors
            switch (suit)
            {
                case EmojiSuit.Sofa:   return "🛋";
                case EmojiSuit.Plant:  return "🌿";
                case EmojiSuit.Coffee: return "☕";
                case EmojiSuit.Art:    return "🎨";
                case EmojiSuit.Key:    return "🔑";
                case EmojiSuit.Box:    return "📦";
                case EmojiSuit.House:  return "🏠";
                default:               return "";
            }
        }

        public static Color GetBadgeColor(EmojiSuit suit)
        {
            switch (suit)
            {
                case EmojiSuit.Sofa:   return new Color(0.90f, 0.45f, 0.35f);
                case EmojiSuit.Plant:  return new Color(0.28f, 0.72f, 0.42f);
                case EmojiSuit.Coffee: return new Color(0.65f, 0.42f, 0.25f);
                case EmojiSuit.Art:    return new Color(0.72f, 0.38f, 0.88f);
                case EmojiSuit.Key:    return new Color(0.95f, 0.76f, 0.18f);
                case EmojiSuit.Box:    return new Color(0.82f, 0.58f, 0.32f);
                case EmojiSuit.House:  return new Color(0.25f, 0.65f, 0.92f);
                default:               return Color.clear;
            }
        }
    }
}

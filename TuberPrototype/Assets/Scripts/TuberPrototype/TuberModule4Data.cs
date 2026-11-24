using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    public enum EggRarity
    {
        Common,
        Rare,
        Crystal
    }

    public enum CraniacState
    {
        Idle,
        Aiming,
        Dropping,
        Grabbing,
        Retracting,
        ResolvingReward
    }

    public enum CraniacBallType
    {
        ViewsBubble,
        BuxBubble,
        BrainsBubble,
        RareCrate
    }

    [Serializable]
    public class EggIncubationSlot
    {
        public string slotId;
        public EggRarity rarity;
        public ContentCategory favoriteCategory;
        public float requiredSeconds;
        public float accumulatedProgressSeconds;
        public long lastSyncUtcTimestamp;
        public bool isReadyToHatch;

        public float RemainingSeconds =>
            Mathf.Max(0f, requiredSeconds - accumulatedProgressSeconds);

        public float NormalizedProgress =>
            requiredSeconds > 0f ? Mathf.Clamp01(accumulatedProgressSeconds / requiredSeconds) : 1f;
    }

    [Serializable]
    public class PetData
    {
        public string petId;
        public string displayName;
        public EggRarity rarity;
        public ContentCategory bonusCategory;
        public float passiveBonusPercent;
    }

    [Serializable]
    public class DeliveryOrderData
    {
        public string orderId;
        public string itemId;
        public long startUtcTimestamp;
        public float durationSeconds;
        public float bonusSkippedSeconds;
        public bool isCompleted;

        public float GetRemainingSeconds(long currentUtc)
        {
            if (isCompleted) return 0f;
            float elapsed = Mathf.Max(0f, currentUtc - startUtcTimestamp) + bonusSkippedSeconds;
            return Mathf.Max(0f, durationSeconds - elapsed);
        }
    }

    [Serializable]
    public class Module4SavePayload
    {
        public List<EggIncubationSlot> activeEggs = new List<EggIncubationSlot>();
        public List<PetData> unlockedPets = new List<PetData>();
        public List<DeliveryOrderData> deliveryQueue = new List<DeliveryOrderData>();
    }
}

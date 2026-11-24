using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    public enum ContentCategory
    {
        Gaming,
        Comedy,
        Music,
        Science,
        Lifestyle
    }

    public enum CurrencyType
    {
        Views,
        Subscribers,
        Bux,
        Brains
    }

    /// <summary>
    /// Definicao estatica de um item posicionavel no catalogo do quarto.
    /// Inclui categoria de conteudo e tag de Vibe do Estudio (Razao e Proporcao).
    /// </summary>
    [Serializable]
    public struct RoomItemDefinition
    {
        public string itemId;
        public string displayName;
        public ContentCategory category;
        public RoomVibeTag vibeTag;
        [Min(1)] public int sizeX;
        [Min(1)] public int sizeY;
        public double viewsCost;
        public int buxCost;
        [Range(0f, 2f)] public float categoryBonusPercent;
        public GameObject prefab;
    }

    /// <summary>
    /// Instancia serializavel de um item ja posicionado na grade isometrica do quarto.
    /// </summary>
    [Serializable]
    public class PlacedItemData
    {
        public string instanceId;
        public string itemId;
        public int gridX;
        public int gridY;
        public bool rotated;
        public ContentCategory category;
        public RoomVibeTag vibeTag;
        public float categoryBonusPercent;
    }

    /// <summary>
    /// Consumivel temporario de multiplicacao de ganhos (Clickbait / Boost).
    /// </summary>
    [Serializable]
    public class ActiveBoostData
    {
        public string boostId;
        public float multiplier;
        public float remainingSeconds;
    }

    /// <summary>
    /// Estado de um video em producao no ciclo ativo.
    /// Suporta tanto taxa continua quanto meta controlada pelo desafio matematico.
    /// </summary>
    [Serializable]
    public class ActiveVideoData
    {
        public string title;
        public ContentCategory category;
        public float durationSeconds;
        public float elapsedSeconds;
        public double accumulatedViews;
        public bool useFixedTargetViews;
        public double targetFinalViews;
        public bool isViral;
        public bool hadSuboptimalPenalty;
        public bool isRunning;

        public float NormalizedProgress =>
            durationSeconds > 0f ? Mathf.Clamp01(elapsedSeconds / durationSeconds) : 0f;
    }

    /// <summary>
    /// Estado central em memoria e payload de persistencia (BaseGameData + RoomData).
    /// </summary>
    [Serializable]
    public class BaseGameState
    {
        public double views = 1000;
        public double subscribers = 400;
        public int bux = 50;
        public int brains = 5;

        public int playerLevel = 1;
        public double currentXp = 0;

        public string floorStyleId = "floor_default";
        public string wallStyleId = "wall_default";

        public long lastUtcTimestamp;
        public string stateChecksum;

        public List<PlacedItemData> roomItems = new List<PlacedItemData>();
    }
}

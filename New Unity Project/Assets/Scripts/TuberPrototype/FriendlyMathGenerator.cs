using System;
using System.Collections.Generic;
using UnityEngine;

namespace TuberPrototype
{
    /// <summary>
    /// Implementa as regras de design matematico:
    /// - Numeros amigaveis para calculo mental rapido (multiplos de 10, 20, 25, 50).
    /// - Escalonamento progressivo de dificuldade por nivel do canal.
    /// - Garantia de desafios contrastantes sem empates triviais.
    /// </summary>
    public static class FriendlyMathGenerator
    {
        private static readonly int[] Tier1Percentages = { 10, 20, 50 };
        private static readonly int[] Tier2Percentages = { 20, 25, 30, 40, 50, 75, 80 };
        private static readonly int[] Tier3Percentages = { 15, 20, 25, 30, 40, 50, 60, 75, 80 };

        private static readonly int[] FriendlyBaseViews = { 200, 400, 500, 600, 800, 1000, 1200, 1500, 2000 };

        public static DifficultyTier GetDifficultyTier(int playerLevel)
        {
            if (playerLevel <= 2) return DifficultyTier.Tier1_Basico;
            if (playerLevel <= 4) return DifficultyTier.Tier2_Intermediario;
            return DifficultyTier.Tier3_Avancado;
        }

        public static VideoChallengePair GenerateVideoChallenge(int playerLevel)
        {
            DifficultyTier tier = GetDifficultyTier(playerLevel);
            int[] pctPool = GetPercentagePool(tier);
            int levelScale = Mathf.Max(1, 1 + (playerLevel - 1) / 2);

            for (int attempt = 0; attempt < 25; attempt++)
            {
                int lowIdx = UnityEngine.Random.Range(0, FriendlyBaseViews.Length - 2);
                int highIdx = UnityEngine.Random.Range(lowIdx + 1, FriendlyBaseViews.Length);

                int baseHigh = FriendlyBaseViews[highIdx] * levelScale;
                int baseLow = FriendlyBaseViews[lowIdx] * levelScale;

                int pctLow = pctPool[UnityEngine.Random.Range(0, Mathf.Max(1, pctPool.Length / 2))];
                int pctHigh = pctPool[UnityEngine.Random.Range(pctPool.Length / 2, pctPool.Length)];

                if (pctLow >= pctHigh) continue;
                if ((baseHigh * pctLow) % 100 != 0 || (baseLow * pctHigh) % 100 != 0) continue;

                int resultA = baseHigh + (baseHigh * pctLow) / 100;
                int resultB = baseLow + (baseLow * pctHigh) / 100;
                if (resultA == resultB) continue;

                ContentCategory catA = PickRandomCategory();
                ContentCategory catB = PickDifferentCategory(catA);

                var propA = new VideoProposal
                {
                    proposalId = Guid.NewGuid().ToString("N"),
                    title = $"Especial de {catA}",
                    category = catA,
                    baseViews = baseHigh,
                    trendBonusPercent = pctLow
                };

                var propB = new VideoProposal
                {
                    proposalId = Guid.NewGuid().ToString("N"),
                    title = $"Desafio de {catB}",
                    category = catB,
                    baseViews = baseLow,
                    trendBonusPercent = pctHigh
                };

                bool swap = UnityEngine.Random.value < 0.5f;
                return new VideoChallengePair
                {
                    optionA = swap ? propB : propA,
                    optionB = swap ? propA : propB
                };
            }

            return new VideoChallengePair
            {
                optionA = new VideoProposal
                {
                    proposalId = "fallback_a",
                    title = "Video de Jogos",
                    category = ContentCategory.Gaming,
                    baseViews = 1000 * levelScale,
                    trendBonusPercent = 20
                },
                optionB = new VideoProposal
                {
                    proposalId = "fallback_b",
                    title = "Video de Culinaria",
                    category = ContentCategory.Lifestyle,
                    baseViews = 600 * levelScale,
                    trendBonusPercent = 80
                }
            };
        }

        public static StudioVibeRequirement GenerateStudioVibe(int playerLevel)
        {
            DifficultyTier tier = GetDifficultyTier(playerLevel);

            return tier switch
            {
                DifficultyTier.Tier1_Basico => new StudioVibeRequirement
                {
                    audienceName = "Publico Casual",
                    tagA = RoomVibeTag.Tecnologia,
                    ratioA = 1,
                    tagB = RoomVibeTag.Decoracao,
                    ratioB = 2,
                    audienceMultiplier = 1.4f
                },
                DifficultyTier.Tier2_Intermediario => UnityEngine.Random.value < 0.5f
                    ? new StudioVibeRequirement
                    {
                        audienceName = "Publico Geek",
                        tagA = RoomVibeTag.Tecnologia,
                        ratioA = 3,
                        tagB = RoomVibeTag.Decoracao,
                        ratioB = 2,
                        audienceMultiplier = 1.75f
                    }
                    : new StudioVibeRequirement
                    {
                        audienceName = "Publico Musical",
                        tagA = RoomVibeTag.Audio,
                        ratioA = 2,
                        tagB = RoomVibeTag.Iluminacao,
                        ratioB = 3,
                        audienceMultiplier = 1.75f
                    },
                _ => new StudioVibeRequirement
                {
                    audienceName = "Publico Pro Studio",
                    tagA = RoomVibeTag.Tecnologia,
                    ratioA = 3,
                    tagB = RoomVibeTag.Iluminacao,
                    ratioB = 4,
                    audienceMultiplier = 2.0f
                }
            };
        }

        public static SponsorChallengePair GenerateSponsorChallenge(int playerLevel, double currentSubscribers, double lastVideoViews)
        {
            DifficultyTier tier = GetDifficultyTier(playerLevel);
            int[] pctPool = GetPercentagePool(tier);

            int friendlySubs = Mathf.Max(100, Mathf.FloorToInt((float)currentSubscribers / 10f) * 10);
            int friendlyLastProfit = Mathf.Max(200, Mathf.FloorToInt((float)lastVideoViews / 10f) * 10);

            int pctSubs = pctPool[UnityEngine.Random.Range(0, pctPool.Length)];
            int pctVideo = pctPool[UnityEngine.Random.Range(0, pctPool.Length)];

            int payoutSubs = Mathf.RoundToInt(friendlySubs * (pctSubs / 100f));
            int payoutVideo = Mathf.RoundToInt(friendlyLastProfit * (pctVideo / 100f));

            if (payoutSubs == payoutVideo)
            {
                pctVideo = pctVideo == 50 ? 20 : 50;
                payoutVideo = Mathf.RoundToInt(friendlyLastProfit * (pctVideo / 100f));
            }

            return new SponsorChallengePair
            {
                offerA = new SponsorOffer
                {
                    sponsorName = "Patrocinador Alfa",
                    basisType = SponsorBasisType.PercentOfSubscribers,
                    percentage = pctSubs,
                    referenceBaseValue = friendlySubs,
                    calculatedPayoutViews = payoutSubs
                },
                offerB = new SponsorOffer
                {
                    sponsorName = "Patrocinador Beta",
                    basisType = SponsorBasisType.PercentOfLastVideoProfit,
                    percentage = pctVideo,
                    referenceBaseValue = friendlyLastProfit,
                    calculatedPayoutViews = payoutVideo
                }
            };
        }

        public static ShopPromotionPair GenerateShopPromotion(string itemId, int unitBasePrice, int playerLevel)
        {
            int cleanPrice = Mathf.Max(100, Mathf.RoundToInt(unitBasePrice / 50f) * 50);
            DifficultyTier tier = GetDifficultyTier(playerLevel);

            int bundleQty = tier == DifficultyTier.Tier1_Basico ? 2 : 3;
            int bundleDiscount = tier == DifficultyTier.Tier1_Basico ? 20 : 25;
            int singleDiscount = tier == DifficultyTier.Tier1_Basico ? 50 : 60;

            return new ShopPromotionPair
            {
                bundleOffer = new ShopDealOption
                {
                    itemId = itemId,
                    label = $"Pacote Economico ({bundleQty}x)",
                    quantity = bundleQty,
                    unitBasePrice = cleanPrice,
                    discountPercent = bundleDiscount
                },
                singleItemOffer = new ShopDealOption
                {
                    itemId = itemId,
                    label = "Oferta Relampago (1x)",
                    quantity = 1,
                    unitBasePrice = cleanPrice,
                    discountPercent = singleDiscount
                }
            };
        }

        public static RenderOptimizationHand GenerateRenderHand(string orderId, float remainingMinutes, int playerLevel)
        {
            DifficultyTier tier = GetDifficultyTier(playerLevel);

            int pct = tier == DifficultyTier.Tier1_Basico
                ? (UnityEngine.Random.value < 0.5f ? 50 : 20)
                : (UnityEngine.Random.value < 0.5f ? 50 : 25);

            int fracDen = pct == 50
                ? (tier == DifficultyTier.Tier1_Basico ? 4 : (UnityEngine.Random.value < 0.5f ? 3 : 4))
                : 2;

            int fixedMins = remainingMinutes >= 45f ? 15
                : remainingMinutes >= 20f ? 10
                : 5;

            var hand = new RenderOptimizationHand
            {
                orderId = orderId,
                currentRemainingMinutes = remainingMinutes,
                cards = new List<RenderReductionCard>
                {
                    new RenderReductionCard
                    {
                        cardId = "card_pct",
                        cardType = RenderCardType.Percentage,
                        percentageValue = pct
                    },
                    new RenderReductionCard
                    {
                        cardId = "card_frac",
                        cardType = RenderCardType.Fraction,
                        fractionNumerator = 1,
                        fractionDenominator = fracDen
                    },
                    new RenderReductionCard
                    {
                        cardId = "card_fixed",
                        cardType = RenderCardType.FixedMinutes,
                        fixedMinutesValue = fixedMins
                    }
                }
            };

            for (int i = hand.cards.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (hand.cards[i], hand.cards[j]) = (hand.cards[j], hand.cards[i]);
            }

            return hand;
        }

        private static int[] GetPercentagePool(DifficultyTier tier)
        {
            return tier switch
            {
                DifficultyTier.Tier1_Basico => Tier1Percentages,
                DifficultyTier.Tier2_Intermediario => Tier2Percentages,
                _ => Tier3Percentages
            };
        }

        private static ContentCategory PickRandomCategory()
        {
            Array values = Enum.GetValues(typeof(ContentCategory));
            return (ContentCategory)values.GetValue(UnityEngine.Random.Range(0, values.Length));
        }

        private static ContentCategory PickDifferentCategory(ContentCategory exclude)
        {
            Array values = Enum.GetValues(typeof(ContentCategory));
            ContentCategory picked = exclude;
            for (int i = 0; i < 10 && picked == exclude; i++)
            {
                picked = (ContentCategory)values.GetValue(UnityEngine.Random.Range(0, values.Length));
            }
            return picked;
        }
    }
}

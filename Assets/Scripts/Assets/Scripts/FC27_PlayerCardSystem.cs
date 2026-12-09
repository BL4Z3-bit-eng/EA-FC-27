using System;
using System.Collections.Generic;
using UnityEngine;

namespace FC27.UltimateTeam
{
    /// <summary>
    /// EA Sports FC 27 Ultimate Team স্টাইল প্লেয়ার কার্ড, প্যাক ওপেনিং এবং ম্যাচ রিওয়ার্ড সিস্টেম
    /// ব্যবহার: আপনার GitHub রিপোজিটরিতে Assets/Scripts/FC27_PlayerCardSystem.cs হিসেবে সেভ করুন
    /// </summary>
    public class FC27_PlayerCardSystem : MonoBehaviour
    {
        public enum CardRarity
        {
            Bronze,         // OVR 55 - 64
            Silver,         // OVR 65 - 74
            GoldRare,       // OVR 75 - 87
            TeamOfTheWeek,  // OVR 85 - 91 (In-Form Black/Gold Card)
            IconLegend      // OVR 90 - 96 (White/Gold Icon Card)
        }

        public enum PlayerPosition { GK, CB, LB, RB, CM, CAM, LW, RW, ST }

        [Serializable]
        public class PlayerCardData
        {
            public string cardId;
            public string playerName;
            public string nationality;
            public string clubName;
            public PlayerPosition position;
            public CardRarity rarity;

            [Header("FC 27 Card Ratings (1 - 99)")]
            [Range(50, 99)] public int overallRating;
            [Range(40, 99)] public int pace;        // PAC
            [Range(40, 99)] public int shooting;    // SHO
            [Range(40, 99)] public int passing;     // PAS
            [Range(40, 99)] public int dribbling;   // DRI
            [Range(40, 99)] public int defending;   // DEF
            [Range(40, 99)] public int physical;    // PHY

            public Sprite playerRenderPortrait; // রিয়েলিস্টিক প্লেয়ার ফেস রেন্ডার
        }

        [Header("=== Club Wallet & Inventory ===")]
        public int clubCoins = 5000;
        public List<PlayerCardData> cardDatabase = new List<PlayerCardData>();
        public List<PlayerCardData> ownedClubCards = new List<PlayerCardData>();
        public List<PlayerCardData> activeStartingEleven = new List<PlayerCardData>(11);

        // কার্ড ওপেনিং ও স্কোয়াড আপডেট ইভেন্ট (UI-এর সাথে কানেক্ট করার জন্য)
        public event Action<PlayerCardData> OnNewCardPacked;
        public event Action<int> OnCoinsUpdated;

        private void Awake()
        {
            if (cardDatabase.Count == 0)
            {
                SeedDefaultRealisticCards();
            }
        }

        /// <summary>
        /// ১. ম্যাচ জেতার পর কয়েন ও ফ্রি রিওয়ার্ড প্যাক প্রদান (FC27_RealisticMatchController থেকে কল হবে)
        /// </summary>
        public PlayerCardData GrantPostMatchRewards(int userGoals, int aiGoals, bool isLegendaryDifficulty)
        {
            int baseCoins = (userGoals > aiGoals) ? 1500 : (userGoals == aiGoals ? 800 : 450);
            int goalBonus = userGoals * 200;
            int difficultyBonus = isLegendaryDifficulty ? 750 : 250;

            int totalEarned = baseCoins + goalBonus + difficultyBonus;
            clubCoins += totalEarned;
            OnCoinsUpdated?.Invoke(clubCoins);

            Debug.Log($"[FC 27 REWARD] Match Complete! Earned {totalEarned} Coins. Total: {clubCoins}");

            // ম্যাচ জিতলে অটোমেটিক একটি রিওয়ার্ড প্যাক আনলক হবে
            if (userGoals > aiGoals)
            {
                return OpenPlayerPack(isPremiumPack: isLegendaryDifficulty);
            }
            return null;
        }

        /// <summary>
        /// ২. FC 27 প্যাক ওপেনিং লজিক (Walkout ও Card Rarity প্রোবাবিলিটি সহ)
        /// </summary>
        public PlayerCardData OpenPlayerPack(bool isPremiumPack)
        {
            int packCost = isPremiumPack ? 2500 : 1000;
            if (clubCoins < packCost)
            {
                Debug.LogWarning("[FC 27 STORE] প্যাক কেনার জন্য পর্যাপ্ত কয়েন নেই!");
                return null;
            }

            clubCoins -= packCost;
            OnCoinsUpdated?.Invoke(clubCoins);

            // র‍্যান্ডমলি কার্ড রেয়ারিটি নির্ধারণ (Walkout System)
            float roll = UnityEngine.Random.Range(0f, 100f);
            CardRarity selectedRarity;

            if (isPremiumPack)
            {
                if (roll < 8f) selectedRarity = CardRarity.IconLegend;          // ৮% চান্স ICON কার্ড
                else if (roll < 28f) selectedRarity = CardRarity.TeamOfTheWeek; // ২০% চান্স TOTW কার্ড
                else selectedRarity = CardRarity.GoldRare;                      // ৭২% চান্স Gold Rare
            }
            else
            {
                if (roll < 15f) selectedRarity = CardRarity.GoldRare;
                else if (roll < 55f) selectedRarity = CardRarity.Silver;
                else selectedRarity = CardRarity.Bronze;
            }

            // ডাটাবেস থেকে ওই রেয়ারিটির প্লেয়ার খুঁজে বের করা
            List<PlayerCardData> pool = cardDatabase.FindAll(c => c.rarity == selectedRarity);
            if (pool.Count == 0) pool = cardDatabase;

            PlayerCardData packedCard = pool[UnityEngine.Random.Range(0, pool.Count)];
            ownedClubCards.Add(packedCard);

            // Walkout অ্যানিমেশন বা UI-তে কার্ড দেখানোর জন্য ইভেন্ট ট্রিগার
            OnNewCardPacked?.Invoke(packedCard);
            Debug.Log($"[PACK WALKOUT!] You packed: {packedCard.playerName} ({packedCard.overallRating} OVR - {packedCard.rarity})");

            return packedCard;
        }

        /// <summary>
        /// ৩. আনলক করা কার্ড মূল একাদশে (Starting 11) যুক্ত করা ও প্লেয়ারের স্পিড/পাওয়ার আপডেট করা
        /// </summary>
        public void EquipCardToSquad(PlayerCardData card, int squadSlotIndex)
        {
            if (squadSlotIndex < 0 || squadSlotIndex >= 11) return;

            while (activeStartingEleven.Count <= squadSlotIndex)
            {
                activeStartingEleven.Add(null);
            }

            activeStartingEleven[squadSlotIndex] = card;
            Debug.Log($"[SQUAD UPDATED] {card.playerName} ({card.overallRating} OVR) এখন প্লেয়িং ১১-এ যুক্ত হয়েছে!");
        }

        /// <summary>
        /// ৪. কার্ডের রেটিং (PAC, SHO, DRI) অনুযায়ী 3D প্লেয়ারের আসল স্পিড ক্যালকুলেট করা
        /// </summary>
        public float CalculateRealSprintSpeed(PlayerCardData card)
        {
            if (card == null) return 7.8f;
            // Pace 50 হলে স্পিড 7.2, আর Pace 99 হলে স্পিড 9.8 (FC 27 রিয়েলিস্টিক স্কেল)
            return Mathf.Lerp(7.2f, 9.8f, (card.pace - 50f) / 49f);
        }

        /// <summary>
        /// ৫. শুরুতে কিছু স্যাম্পল FC 27 কার্ড ডাটাবেসে লোড করা
        /// </summary>
        private void SeedDefaultRealisticCards()
        {
            cardDatabase.Add(new PlayerCardData {
                cardId = "FC27_ICON_01", playerName = "R. Nazario (Icon)", nationality = "Brazil", clubName = "ICONS",
                position = PlayerPosition.ST, rarity = CardRarity.IconLegend,
                overallRating = 95, pace = 97, shooting = 96, passing = 84, dribbling = 96, defending = 45, physical = 80
            });

            cardDatabase.Add(new PlayerCardData {
                cardId = "FC27_TOTW_01", playerName = "K. Mbappe (TOTW)", nationality = "France", clubName = "Real Madrid",
                position = PlayerPosition.ST, rarity = CardRarity.TeamOfTheWeek,
                overallRating = 92, pace = 98, shooting = 91, passing = 82, dribbling = 94, defending = 38, physical = 81
            });

            cardDatabase.Add(new PlayerCardData {
                cardId = "FC27_GOLD_01", playerName = "J. Bellingham", nationality = "England", clubName = "Real Madrid",
                position = PlayerPosition.CAM, rarity = CardRarity.GoldRare,
                overallRating = 90, pace = 83, shooting = 88, passing = 87, dribbling = 90, defending = 79, physical = 85
            });

            cardDatabase.Add(new PlayerCardData {
                cardId = "FC27_SILVER_01", playerName = "A. Rising Star", nationality = "Argentina", clubName = "Buenos Aires FC",
                position = PlayerPosition.LW, rarity = CardRarity.Silver,
                overallRating = 73, pace = 84, shooting = 70, passing = 69, dribbling = 76, defending = 35, physical = 62
            });

            cardDatabase.Add(new PlayerCardData {
                cardId = "FC27_BRONZE_01", playerName = "M. Academy", nationality = "India", clubName = "Kolkata United",
                position = PlayerPosition.CM, rarity = CardRarity.Bronze,
                overallRating = 62, pace = 68, shooting = 58, passing = 64, dribbling = 63, defending = 57, physical = 61
            });
        }
    }
}

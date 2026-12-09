using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FC27.CareerAndSave
{
    /// <summary>
    /// EA Sports FC 27 অফলাইন চ্যাম্পিয়ন্স টুর্নামেন্ট, রোবট (AI) ক্লাব লিগ টেবিল
    /// এবং প্লেয়ারের কয়েন, কার্ড ও প্রোগ্রেস পার্মানেন্টলি সেভ করার সিস্টেম।
    /// GitHub Path: Assets/Scripts/FC27_TournamentAndSaveSystem.cs
    /// </summary>
    public class FC27_TournamentAndSaveSystem : MonoBehaviour
    {
        [Serializable]
        public class AIClubTeam
        {
            public string clubName;
            public int overallRating;
            public int matchesPlayed;
            public int wins;
            public int draws;
            public int losses;
            public int goalDifference;
            public int points;
            public bool isUserClub;
        }

        [Serializable]
        public class PlayerSaveProfile
        {
            public string managerName = "FC27 Champion";
            public int savedCoins = 5000;
            public int totalMatchesWon = 0;
            public int totalGoalsScored = 0;
            public List<string> unlockedCardIds = new List<string>();
            public List<string> activeSquadCardIds = new List<string>();
            public List<AIClubTeam> tournamentStandings = new List<AIClubTeam>();
        }

        [Header("=== Current Save Profile ===")]
        public PlayerSaveProfile currentProfile = new PlayerSaveProfile();
        private string saveFilePath;

        private void Awake()
        {
            // মোবাইল (Android/iOS) এবং পিসি (Windows/Mac) উভয় জায়গায় নিরাপদ সেভ পাথ
            saveFilePath = Path.Combine(Application.persistentDataPath, "fc27_career_save.json");
            LoadGameData();
        }

        /// <summary>
        /// ১. নতুন টুর্নামেন্ট শুরু করা (ইউজার ক্লাব বনাম ৭টি এলিট রোবট AI ক্লাব)
        /// </summary>
        public void StartNewChampionsLeague(string userClubName)
        {
            currentProfile.tournamentStandings = new List<AIClubTeam>
            {
                new AIClubTeam { clubName = userClubName, overallRating = 84, isUserClub = true },
                new AIClubTeam { clubName = "Madrid Blancos AI", overallRating = 91, isUserClub = false },
                new AIClubTeam { clubName = "Manchester Cityzens AI", overallRating = 90, isUserClub = false },
                new AIClubTeam { clubName = "Munich Bavaria AI", overallRating = 89, isUserClub = false },
                new AIClubTeam { clubName = "Paris Rouges AI", overallRating = 88, isUserClub = false },
                new AIClubTeam { clubName = "Catalonia Blaugrana AI", overallRating = 88, isUserClub = false },
                new AIClubTeam { clubName = "Merseyside Reds AI", overallRating = 87, isUserClub = false },
                new AIClubTeam { clubName = "Milan Nerazzurri AI", overallRating = 86, isUserClub = false }
            };

            SaveGameData();
            Debug.Log("[FC 27 TOURNAMENT] New Champions League Season Started!");
        }

        /// <summary>
        /// ২. ম্যাচ শেষ হলে ইউজারের রেজাল্ট আপডেট করা ও বাকি রোবট (AI) টিমগুলোর ম্যাচ সিমুলেট করা
        /// </summary>
        public void RecordMatchAndSimulateRound(string opponentBotClubName, int userGoals, int botGoals)
        {
            AIClubTeam userTeam = currentProfile.tournamentStandings.Find(t => t.isUserClub);
            AIClubTeam opponentTeam = currentProfile.tournamentStandings.Find(t => t.clubName == opponentBotClubName);

            if (userTeam != null && opponentTeam != null)
            {
                UpdateTeamStats(userTeam, userGoals, botGoals);
                UpdateTeamStats(opponentTeam, botGoals, userGoals);
            }

            // ইউজারের ক্যারিয়ার স্ট্যাটস আপডেট
            currentProfile.totalGoalsScored += userGoals;
            if (userGoals > botGoals) currentProfile.totalMatchesWon++;

            // বাকি রোবট টিমগুলোর নিজেদের মধ্যে ম্যাচ সিমুলেট করা
            List<AIClubTeam> otherBots = currentProfile.tournamentStandings.FindAll(
                t => !t.isUserClub && t.clubName != opponentBotClubName
            );

            for (int i = 0; i + 1 < otherBots.Count; i += 2)
            {
                AIClubTeam botA = otherBots[i];
                AIClubTeam botB = otherBots[i + 1];

                // টিম রেটিং অনুযায়ী বাস্তবসম্মত গোল সিমুলেশন
                int goalsA = UnityEngine.Random.Range(0, 4) + (botA.overallRating > botB.overallRating ? 1 : 0);
                int goalsB = UnityEngine.Random.Range(0, 4);

                UpdateTeamStats(botA, goalsA, goalsB);
                UpdateTeamStats(botB, goalsB, goalsA);
            }

            // পয়েন্ট টেবিল সর্ট করা (বেশি পয়েন্ট ও গোল ব্যবধান অনুযায়ী)
            currentProfile.tournamentStandings.Sort((a, b) =>
            {
                int ptsCompare = b.points.CompareTo(a.points);
                return ptsCompare != 0 ? ptsCompare : b.goalDifference.CompareTo(a.goalDifference);
            });

            SaveGameData();
        }

        private void UpdateTeamStats(AIClubTeam team, int scored, int conceded)
        {
            team.matchesPlayed++;
            team.goalDifference += (scored - conceded);

            if (scored > conceded)
            {
                team.wins++;
                team.points += 3;
            }
            else if (scored == conceded)
            {
                team.draws++;
                team.points += 1;
            }
            else
            {
                team.losses++;
            }
        }

        /// <summary>
        /// ৩. কয়েন ও আনলক করা প্লেয়ার কার্ড সেভ প্রোফাইলে যুক্ত করা
        /// </summary>
        public void SaveUnlockedCard(string cardId, int updatedCoins)
        {
            currentProfile.savedCoins = updatedCoins;
            if (!currentProfile.unlockedCardIds.Contains(cardId))
            {
                currentProfile.unlockedCardIds.Add(cardId);
            }
            SaveGameData();
        }

        /// <summary>
        /// ৪. JSON ফরম্যাটে লোকাল স্টোরেজে ডাটা সেভ করা
        /// </summary>
        public void SaveGameData()
        {
            try
            {
                string json = JsonUtility.ToJson(currentProfile, true);
                File.WriteAllText(saveFilePath, json);
                Debug.Log($"[FC 27 SAVE] Game data saved successfully at: {saveFilePath}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FC 27 SAVE ERROR] Failed to save data: {ex.Message}");
            }
        }

        /// <summary>
        /// ৫. গেম ওপেন করলে আগের সেভ করা ডাটা অটোমেটিক লোড করা
        /// </summary>
        public void LoadGameData()
        {
            try
            {
                if (File.Exists(saveFilePath))
                {
                    string json = File.ReadAllText(saveFilePath);
                    currentProfile = JsonUtility.FromJson<PlayerSaveProfile>(json);
                    Debug.Log($"[FC 27 LOAD] Welcome back {currentProfile.managerName}! Coins: {currentProfile.savedCoins}");
                }
                else
                {
                    StartNewChampionsLeague("Your FC 27 Club");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FC 27 LOAD ERROR] Failed to load save file: {ex.Message}");
            }
        }
    }
}

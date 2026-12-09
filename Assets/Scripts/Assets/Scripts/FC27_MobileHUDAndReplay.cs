using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FC27.UIAndReplay
{
    /// <summary>
    /// EA Sports FC 27 মোবাইল টাচ HUD কন্ট্রোল (Through Ball, Finesse Shot, Skill Move)
    /// এবং গোল হওয়ার পর স্লো-মোশন Instant Goal Replay ক্যামেরা সিস্টেম।
    /// File Name: FC27_MobileHUDAndReplay.cs
    /// </summary>
    public class FC27_MobileHUDAndReplay : MonoBehaviour
    {
        [SerializableStruct]
        public struct ReplayFrame
        {
            public Vector3 ballPosition;
            public Quaternion ballRotation;
            public List<Vector3> playerPositions;
            public List<Quaternion> playerRotations;
        }

        [Header("=== Instant Goal Replay Settings ===")]
        public Transform replayCamera;
        public Transform mainBroadcastCamera;
        public Rigidbody ballRigidbody;
        public List<Transform> allMatchPlayers = new List<Transform>();
        public float replayBufferSeconds = 6f; // শেষ ৬ সেকেন্ডের গোল রিপ্লে রেকর্ড হবে
        public float replaySlowMoScale = 0.55f;

        [Header("=== Mobile Touch HUD Buttons ===")]
        public Button btnShoot;
        public Button btnPass;
        public Button btnThroughBall;
        public Button btnSkillMove;
        public Button btnSprint;
        public Image shotPowerFillImage;

        [Header("=== Broadcast Scoreboard UI ===")]
        public Text timerText;
        public Text homeScoreText;
        public Text awayScoreText;
        public GameObject goalBannerOverlay;

        private Queue<ReplayFrame> replayBuffer = new Queue<ReplayFrame>();
        private int maxBufferFrames;
        private bool isPlayingReplay = false;

        // ইভেন্ট ডেলিগেট (FC27_RealisticMatchController-এর সাথে যুক্ত করার জন্য)
        public System.Action OnShootPressed;
        public System.Action OnPassPressed;
        public System.Action OnThroughBallPressed;
        public System.Action OnSkillMovePressed;
        public System.Action<bool> OnSprintHeld;

        private void Start()
        {
            maxBufferFrames = Mathf.RoundToInt(replayBufferSeconds / Time.fixedDeltaTime);
            BindTouchButtons();

            if (replayCamera != null) replayCamera.gameObject.SetActive(false);
            if (goalBannerOverlay != null) goalBannerOverlay.SetActive(false);
        }

        private void FixedUpdate()
        {
            if (!isPlayingReplay)
            {
                RecordReplayFrame();
            }
        }

        /// <summary>
        /// ১. মোবাইল স্ক্রিনের টাচ বাটনগুলো কানেক্ট করা
        /// </summary>
        private void BindTouchButtons()
        {
            if (btnShoot != null) btnShoot.onClick.AddListener(() => OnShootPressed?.Invoke());
            if (btnPass != null) btnPass.onClick.AddListener(() => OnPassPressed?.Invoke());
            if (btnThroughBall != null) btnThroughBall.onClick.AddListener(() => OnThroughBallPressed?.Invoke());
            if (btnSkillMove != null) btnSkillMove.onClick.AddListener(() => OnSkillMovePressed?.Invoke());
        }

        public void SetSprintState(bool isHolding)
        {
            OnSprintHeld?.Invoke(isHolding);
        }

        public void UpdateShotPowerBar(float normalizedPower)
        {
            if (shotPowerFillImage != null)
            {
                shotPowerFillImage.fillAmount = Mathf.Clamp01(normalizedPower);
                shotPowerFillImage.color = Color.Lerp(Color.green, Color.red, normalizedPower);
            }
        }

        /// <summary>
        /// ২. ব্রডকাস্ট স্কোরবোর্ড আপডেট
        /// </summary>
        public void UpdateScoreboardHUD(float elapsedSeconds, float totalDuration, int homeGoals, int awayGoals)
        {
            if (homeScoreText != null) homeScoreText.text = homeGoals.ToString();
            if (awayScoreText != null) awayScoreText.text = awayGoals.ToString();

            if (timerText != null && totalDuration > 0f)
            {
                float scaledMinutes = (elapsedSeconds / totalDuration) * 90f;
                int mins = Mathf.FloorToInt(scaledMinutes);
                int secs = Mathf.FloorToInt((scaledMinutes - mins) * 60f);
                timerText.text = $"{mins:00}:{secs:00}";
            }
        }

        /// <summary>
        /// ৩. প্রতি ফ্রেমে বল ও প্লেয়ারদের পজিশন রেকর্ড করা (রিপ্লের জন্য)
        /// </summary>
        private void RecordReplayFrame()
        {
            if (ballRigidbody == null) return;

            ReplayFrame frame = new ReplayFrame
            {
                ballPosition = ballRigidbody.position,
                ballRotation = ballRigidbody.rotation,
                playerPositions = new List<Vector3>(allMatchPlayers.Count),
                playerRotations = new List<Quaternion>(allMatchPlayers.Count)
            };

            foreach (var p in allMatchPlayers)
            {
                if (p != null)
                {
                    frame.playerPositions.Add(p.position);
                    frame.playerRotations.Add(p.rotation);
                }
            }

            replayBuffer.Enqueue(frame);
            if (replayBuffer.Count > maxBufferFrames)
            {
                replayBuffer.Dequeue();
            }
        }

        /// <summary>
        /// ৪. গোল হওয়ার পর স্লো-মোশন Instant Goal Replay চালানো
        /// </summary>
        public void TriggerGoalReplaySequence()
        {
            if (isPlayingReplay || replayBuffer.Count == 0) return;
            StartCoroutine(PlayGoalReplayCoroutine());
        }

        private IEnumerator PlayGoalReplayCoroutine()
        {
            isPlayingReplay = true;
            if (goalBannerOverlay != null) goalBannerOverlay.SetActive(true);

            yield return new WaitForSeconds(1.2f);
            if (goalBannerOverlay != null) goalBannerOverlay.SetActive(false);

            // মেইন ক্যামেরা বন্ধ করে রিপ্লে ক্যামেরা চালু করা
            if (mainBroadcastCamera != null) mainBroadcastCamera.gameObject.SetActive(false);
            if (replayCamera != null) replayCamera.gameObject.SetActive(true);

            ReplayFrame[] frames = replayBuffer.ToArray();
            Time.timeScale = replaySlowMoScale;

            for (int i = 0; i < frames.Length; i++)
            {
                ReplayFrame f = frames[i];
                ballRigidbody.position = f.ballPosition;
                ballRigidbody.rotation = f.ballRotation;

                for (int j = 0; j < Mathf.Min(allMatchPlayers.Count, f.playerPositions.Count); j++)
                {
                    if (allMatchPlayers[j] != null)
                    {
                        allMatchPlayers[j].position = f.playerPositions[j];
                        allMatchPlayers[j].rotation = f.playerRotations[j];
                    }
                }

                // রিপ্লে ক্যামেরা বলের কাছাকাছি সিনেম্যাটিক অ্যাঙ্গেলে ফোকাস করবে
                if (replayCamera != null)
                {
                    Vector3 cinematicOffset = new Vector3(-6f, 3.2f, -7f);
                    replayCamera.position = Vector3.Lerp(replayCamera.position, f.ballPosition + cinematicOffset, 0.25f);
                    replayCamera.LookAt(f.ballPosition);
                }

                yield return new WaitForFixedUpdate();
            }

            // রিপ্লে শেষে স্বাভাবিক গেমে ফিরে আসা
            Time.timeScale = 1f;
            if (replayCamera != null) replayCamera.gameObject.SetActive(false);
            if (mainBroadcastCamera != null) mainBroadcastCamera.gameObject.SetActive(true);

            replayBuffer.Clear();
            isPlayingReplay = false;
        }
    }

    public class SerializableStructAttribute : System.Attribute { }
}

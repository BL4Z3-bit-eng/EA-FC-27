using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FC27.CoreEngine
{
    /// <summary>
    /// EA Sports FC 27 স্টাইল ফটোরিয়ালিস্টিক ফুটবল গেম কন্ট্রোলার (Unity HDRP / URP Compatible)
    /// ফিচার: ম্যাগনাস ইফেক্ট কার্ভ বল ফিজিক্স, অ্যানিমেটর রুট মোশন, এবং অফলাইন স্মার্ট রোবট (AI)
    /// </summary>
    public class FC27_RealisticMatchController : MonoBehaviour
    {
        public enum AIDifficulty { Amateur, SemiPro, WorldClass, Legendary }
        public enum TeamSide { HomeUser, AwayRobotAI }

        [Header("=== Match & Broadcast Settings ===")]
        public AIDifficulty botDifficulty = AIDifficulty.WorldClass;
        public float matchDurationSeconds = 180f; // ৩ মিনিটের ফুল ম্যাচ
        public Transform homeGoalTarget;
        public Transform awayGoalTarget;

        [Header("=== Photorealistic Ball Physics (Magnus Effect) ===")]
        public Rigidbody ballRigidbody;
        public float grassFriction = 0.985f;
        public float airDrag = 0.994f;
        public float magnusCurveMultiplier = 0.045f; // বল বাতাসে বাঁক নেওয়ার (Curve) শক্তি
        private Vector3 ballSpinVector;

        [Header("=== Players & Robot AI Roster ===")]
        public List<FootballerEntity> homePlayers = new List<FootballerEntity>();
        public List<FootballerEntity> awayRobotPlayers = new List<FootballerEntity>();
        public FootballerEntity activeUserPlayer;
        public FootballerEntity currentBallOwner;

        [Header("=== Broadcast Camera Rig ===")]
        public Transform broadcastCamera;
        public Vector3 teleBroadcastOffset = new Vector3(0f, 18.5f, -26.0f);
        public float cameraSmoothSpeed = 6.5f;

        // ম্যাচ স্কোর ও টাইমার স্টেট
        private int homeScore = 0;
        private int awayScore = 0;
        private float elapsedMatchTime = 0f;
        private bool isMatchActive = false;
        private float shotChargeTimer = 0f;
        private bool isChargingShot = false;

        private void Start()
        {
            InitializeMatch();
        }

        public void InitializeMatch()
        {
            homeScore = 0;
            awayScore = 0;
            elapsedMatchTime = 0f;
            isMatchActive = true;

            // স্ট্রাইকারকে ডিফল্ট ইউজার কন্ট্রোল দেওয়া হলো
            if (homePlayers.Count > 0)
            {
                activeUserPlayer = homePlayers[0];
            }

            ResetKickoffPositions(TeamSide.HomeUser);
        }

        private void Update()
        {
            if (!isMatchActive) return;

            elapsedMatchTime += Time.deltaTime;
            if (elapsedMatchTime >= matchDurationSeconds)
            {
                EndMatch();
                return;
            }

            HandleUserInput();
            UpdateRobotAI_Logic();
            UpdateAllPlayersAnimation();
        }

        private void FixedUpdate()
        {
            ApplyRealisticBallPhysics();
            UpdateBroadcastCamera();
        }

        /// <summary>
        /// ১. ইউজার ইনপুট, স্প্রিন্ট, পাস এবং পাওয়ার কার্ভ শট কন্ট্রোল
        /// </summary>
        private void HandleUserInput()
        {
            if (activeUserPlayer == null) return;

            float moveX = Input.GetAxis("Horizontal");
            float moveZ = Input.GetAxis("Vertical");
            bool isSprinting = Input.GetKey(KeyCode.LeftShift) || Input.GetButton("Fire3");

            Vector3 inputDir = new Vector3(moveX, 0f, moveZ).normalized;
            float baseSpeed = isSprinting ? activeUserPlayer.sprintSpeed : activeUserPlayer.jogSpeed;

            // রিয়েলিস্টিক মোমেন্টাম ও টার্নিং ফিজিক্স
            activeUserPlayer.MovePlayer(inputDir, baseSpeed, Time.deltaTime);

            // শট চার্জ শুরু (Space বা মাউস বাম বাটন)
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
            {
                isChargingShot = true;
                shotChargeTimer = 0f;
            }

            if (isChargingShot)
            {
                shotChargeTimer = Mathf.Clamp(shotChargeTimer + Time.deltaTime * 1.4f, 0f, 1f);
            }

            // শট রিলিজ বা স্ট্যান্ডিং ট্যাকল
            if (Input.GetKeyUp(KeyCode.Space) || Input.GetMouseButtonUp(0))
            {
                if (currentBallOwner == activeUserPlayer)
                {
                    ExecuteCurveShot(activeUserPlayer, awayGoalTarget.position, shotChargeTimer);
                }
                else
                {
                    activeUserPlayer.PerformStandingTackle(ballRigidbody);
                }
                isChargingShot = false;
                shotChargeTimer = 0f;
            }

            // পাস অথবা প্লেয়ার সুইচ (E বা ডান বাটন)
            if (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(1))
            {
                if (currentBallOwner == activeUserPlayer)
                {
                    ExecuteSmartPass(activeUserPlayer, homePlayers);
                }
                else
                {
                    SwitchToNearestUserPlayer();
                }
            }
        }

        /// <summary>
        /// ২. অফলাইন স্মার্ট রোবট (AI) ইন্টেলিজেন্স ও ট্যাকটিক্যাল পজিশনিং
        /// </summary>
        private void UpdateRobotAI_Logic()
        {
            float aiSpeedMultiplier = GetAIDifficultyMultiplier();

            // প্রতিপক্ষ রোবট টিম (AwayRobotAI) কন্ট্রোল
            FootballerEntity closestBot = GetClosestPlayerToBall(awayRobotPlayers);

            foreach (var bot in awayRobotPlayers)
            {
                if (bot.isGoalkeeper)
                {
                    bot.UpdateGoalkeeperAI(ballRigidbody.position, homeGoalTarget.position);
                    continue;
                }

                // রোবটের পায়ে বল থাকলে
                if (currentBallOwner == bot)
                {
                    float distToUserGoal = Vector3.Distance(bot.transform.position, homeGoalTarget.position);
                    if (distToUserGoal < 22f)
                    {
                        // গোলের রেঞ্জে এলে ফিনেস শট নেবে
                        ExecuteCurveShot(bot, homeGoalTarget.position, Random.Range(0.65f, 0.92f));
                    }
                    else
                    {
                        // ড্রিবলিং করে ইউজার গোলপোস্টের দিকে এগোবে
                        Vector3 attackDir = (homeGoalTarget.position - bot.transform.position).normalized;
                        bot.MovePlayer(attackDir, bot.sprintSpeed * aiSpeedMultiplier, Time.deltaTime);
                    }
                }
                // বল দখল করার জন্য তাড়া করা বা ফর্মেশন ধরে রাখা
                else if (bot == closestBot)
                {
                    Vector3 chaseDir = (ballRigidbody.position - bot.transform.position).normalized;
                    bot.MovePlayer(chaseDir, bot.sprintSpeed * aiSpeedMultiplier, Time.deltaTime);
                    bot.TryInterceptBall(ballRigidbody, ref currentBallOwner);
                }
                else
                {
                    // ট্যাকটিক্যাল অফ-বল মুভমেন্ট
                    Vector3 tacticalTarget = bot.formationAnchor.position + (ballRigidbody.position * 0.35f);
                    tacticalTarget.y = 0f;
                    Vector3 posDir = (tacticalTarget - bot.transform.position);
                    if (posDir.magnitude > 1.5f)
                    {
                        bot.MovePlayer(posDir.normalized, bot.jogSpeed * aiSpeedMultiplier, Time.deltaTime);
                    }
                }
            }

            // ইউজারের সতীর্থ AI (যারা বর্তমানে ইউজারের কন্ট্রোলে নেই)
            foreach (var mate in homePlayers)
            {
                if (mate == activeUserPlayer) continue;
                if (mate.isGoalkeeper)
                {
                    mate.UpdateGoalkeeperAI(ballRigidbody.position, awayGoalTarget.position);
                    continue;
                }

                Vector3 supportPos = mate.formationAnchor.position + (ballRigidbody.position * 0.35f);
                supportPos.y = 0f;
                Vector3 dir = supportPos - mate.transform.position;
                if (dir.magnitude > 1.5f)
                {
                    mate.MovePlayer(dir.normalized, mate.jogSpeed, Time.deltaTime);
                }
            }
        }

        /// <summary>
        /// ৩. রিয়েলিস্টিক ফুটবল ফিজিক্স (Magnus Effect কার্ভ শট ও ঘাসের ঘর্ষণ)
        /// </summary>
        private void ApplyRealisticBallPhysics()
        {
            if (currentBallOwner != null)
            {
                // ড্রিবলিং অবস্থায় বল প্লেয়ারের পায়ের সামনে থাকবে
                Vector3 dribblePos = currentBallOwner.transform.position + currentBallOwner.transform.forward * 0.75f;
                dribblePos.y = 0.11f; // ফিফা স্ট্যান্ডার্ড বল রেডিয়াস (১১ সেমি)
                ballRigidbody.position = Vector3.Lerp(ballRigidbody.position, dribblePos, 18f * Time.fixedDeltaTime);
                ballRigidbody.velocity = Vector3.zero;
                return;
            }

            // বাতাসে থাকলে ম্যাগনাস ইফেক্ট (কার্ভ ফোর্স) প্রয়োগ
            if (ballRigidbody.position.y > 0.15f)
            {
                Vector3 magnusForce = Vector3.Cross(ballSpinVector, ballRigidbody.velocity) * magnusCurveMultiplier;
                ballRigidbody.AddForce(magnusForce, ForceMode.Acceleration);
                ballRigidbody.velocity *= airDrag;
            }
            else
            {
                // ঘাসের ওপর গড়ানোর সময় ঘর্ষণ
                ballRigidbody.velocity *= grassFriction;
                ballSpinVector *= 0.95f;
            }
        }

        private void ExecuteCurveShot(FootballerEntity shooter, Vector3 goalPos, float powerNormalized)
        {
            currentBallOwner = null;
            shooter.TriggerKickAnimation();

            // গোলপোস্টের কোণায় নিখুঁত টার্গেট সেট করা
            Vector3 targetOffset = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(0.4f, 2.1f), 0f);
            Vector3 shotDirection = ((goalPos + targetOffset) - ballRigidbody.position).normalized;

            float shotForce = Mathf.Lerp(16f, 34f, powerNormalized);
            ballRigidbody.velocity = shotDirection * shotForce;

            // কার্ভ শটের জন্য সাইড-স্পিন (Magnus Spin) যোগ করা
            ballSpinVector = new Vector3(0f, Random.Range(-18f, 18f), 0f);
        }

        private void ExecuteSmartPass(FootballerEntity passer, List<FootballerEntity> teammates)
        {
            FootballerEntity bestTarget = null;
            float bestScore = -Mathf.Infinity;

            foreach (var mate in teammates)
            {
                if (mate == passer || mate.isGoalkeeper) continue;
                Vector3 toMate = mate.transform.position - passer.transform.position;
                float alignment = Vector3.Dot(passer.transform.forward, toMate.normalized);
                float score = (alignment * 20f) - (toMate.magnitude * 0.35f);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = mate;
                }
            }

            if (bestTarget != null)
            {
                currentBallOwner = null;
                passer.TriggerKickAnimation();
                Vector3 passDir = (bestTarget.transform.position - ballRigidbody.position).normalized;
                float passSpeed = Mathf.Clamp(Vector3.Distance(passer.transform.position, bestTarget.transform.position) * 1.25f, 12f, 24f);
                ballRigidbody.velocity = passDir * passSpeed;
                activeUserPlayer = bestTarget;
            }
        }

        private void SwitchToNearestUserPlayer()
        {
            FootballerEntity nearest = GetClosestPlayerToBall(homePlayers);
            if (nearest != null && !nearest.isGoalkeeper)
            {
                activeUserPlayer = nearest;
            }
        }

        private FootballerEntity GetClosestPlayerToBall(List<FootballerEntity> squad)
        {
            FootballerEntity closest = null;
            float minDist = Mathf.Infinity;

            foreach (var p in squad)
            {
                if (p.isGoalkeeper) continue;
                float d = Vector3.Distance(p.transform.position, ballRigidbody.position);
                if (d < minDist)
                {
                    minDist = d;
                    closest = p;
                }
            }
            return closest;
        }

        private float GetAIDifficultyMultiplier()
        {
            switch (botDifficulty)
            {
                case AIDifficulty.Amateur: return 0.72f;
                case AIDifficulty.SemiPro: return 0.85f;
                case AIDifficulty.Legendary: return 1.15f;
                default: return 0.98f; // WorldClass
            }
        }

        private void UpdateAllPlayersAnimation()
        {
            foreach (var p in homePlayers) p.SyncAnimatorParameters();
            foreach (var p in awayRobotPlayers) p.SyncAnimatorParameters();
        }

        private void UpdateBroadcastCamera()
        {
            if (broadcastCamera == null || ballRigidbody == null) return;
            Vector3 desiredPos = ballRigidbody.position + teleBroadcastOffset;
            desiredPos.x = Mathf.Clamp(desiredPos.x, -22f, 22f);
            broadcastCamera.position = Vector3.Lerp(broadcastCamera.position, desiredPos, cameraSmoothSpeed * Time.fixedDeltaTime);
            broadcastCamera.LookAt(ballRigidbody.position + Vector3.forward * 2.5f);
        }

        public void OnGoalScored(TeamSide scoringTeam)
        {
            if (scoringTeam == TeamSide.HomeUser) homeScore++;
            else awayScore++;

            ResetKickoffPositions(scoringTeam == TeamSide.HomeUser ? TeamSide.AwayRobotAI : TeamSide.HomeUser);
        }

        private void ResetKickoffPositions(TeamSide kickoffSide)
        {
            currentBallOwner = null;
            ballRigidbody.position = new Vector3(0f, 0.11f, 0f);
            ballRigidbody.velocity = Vector3.zero;
            ballSpinVector = Vector3.zero;

            foreach (var p in homePlayers) p.ResetToAnchor();
            foreach (var p in awayRobotPlayers) p.ResetToAnchor();
        }

        private void EndMatch()
        {
            isMatchActive = false;
            Debug.Log($"FULL TIME! YOU {homeScore} - {awayScore} BOT AI");
        }
    }

    /// <summary>
    /// ৪. হাই-পলি ফটোরিয়ালিস্টিক হিউম্যান প্লেয়ার এন্টিটি ও অ্যানিমেশন কন্ট্রোলার
    /// </summary>
    [System.Serializable]
    public class FootballerEntity
    {
        public string playerName;
        public Transform transform;
        public Animator humanoidAnimator;
        public Transform formationAnchor;
        public bool isGoalkeeper = false;

        public float jogSpeed = 5.2f;
        public float sprintSpeed = 8.4f;
        private Vector3 currentVelocity;

        public void MovePlayer(Vector3 direction, float targetSpeed, float dt)
        {
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 12f * dt);
                currentVelocity = Vector3.Lerp(currentVelocity, direction * targetSpeed, 8f * dt);
            }
            else
            {
                currentVelocity = Vector3.Lerp(currentVelocity, Vector3.zero, 10f * dt);
            }

            transform.position += currentVelocity * dt;
        }

        public void TryInterceptBall(Rigidbody ball, ref FootballerEntity currentOwner)
        {
            if (Vector3.Distance(transform.position, ball.position) < 1.05f && ball.position.y < 1.2f)
            {
                currentOwner = this;
            }
        }

        public void PerformStandingTackle(Rigidbody ball)
        {
            if (humanoidAnimator != null) humanoidAnimator.SetTrigger("Tackle");
            if (Vector3.Distance(transform.position, ball.position) < 1.6f)
            {
                ball.velocity = transform.forward * 6f;
            }
        }

        public void UpdateGoalkeeperAI(Vector3 ballPos, Vector3 goalCenter)
        {
            Vector3 targetPos = new Vector3(Mathf.Clamp(ballPos.x * 0.6f, -3.5f, 3.5f), 0f, goalCenter.z);
            transform.position = Vector3.Lerp(transform.position, targetPos, 5f * Time.deltaTime);
            transform.LookAt(new Vector3(ballPos.x, 0f, ballPos.z));
        }

        public void TriggerKickAnimation()
        {
            if (humanoidAnimator != null) humanoidAnimator.SetTrigger("Kick");
        }

        public void SyncAnimatorParameters()
        {
            if (humanoidAnimator == null) return;
            humanoidAnimator.SetFloat("Speed", currentVelocity.magnitude);
        }

        public void ResetToAnchor()
        {
            if (formationAnchor != null)
            {
                transform.position = formationAnchor.position;
                transform.rotation = formationAnchor.rotation;
            }
            currentVelocity = Vector3.zero;
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace StepIK.Sandbox
{
    [DefaultExecutionOrder(-100)]
    public sealed class MinigameController : MonoBehaviour
    {
        // Props live off the walkable layer so the foot probes never attach to them.
        public const int ObstacleLayer = 2;
        private const float BodyRadius = 0.23f;
        private const float ObstacleSkin = 0.025f;
        [SerializeField] private Animator player;
        [SerializeField] private CrowdProfile gait;
        [SerializeField] private Camera view;
        [SerializeField] private Transform[] coins;
        [SerializeField] private TMP_Text score, instructions;
        [SerializeField] private LayerMask walkableLayers = 1;
        [SerializeField] private string studioScene;

        private readonly ManualSprintState sprint = new ManualSprintState();
        private StepIKController feet;
        private float speed, phase, idleTime, yaw, pitch = 18f;
        private Vector3 cameraFocus;
        private int collected;
        private bool useIK, loading;

        public void Configure(Animator animator, CrowdProfile profile, Camera camera, Transform[] pickups,
            TMP_Text progressLabel, TMP_Text controlsLabel, string returnScene)
        {
            player = animator;
            gait = profile;
            view = camera;
            coins = pickups;
            score = progressLabel;
            instructions = controlsLabel;
            studioScene = returnScene;
        }

        private void Awake()
        {
            cameraFocus = player.transform.position + Vector3.up * 1.12f;
            player.speed = 0f;
            feet = player.gameObject.AddComponent<StepIKController>();
            useIK = feet.TryBindHumanoid(player, walkableLayers, player.transform.position.y, out string error);
            if (useIK)
            {
                feet.settings.useHeightBasedSwingFade = false;
                feet.SetMode(TestMode.StepIK);
                feet.StartSimulation();
            }
            else
            {
                feet.enabled = false;
                Debug.LogError($"Minigame could not bind STEP-IK: {error}", this);
            }
        }

        private void Start()
        {
            CaptureMouse();
            RefreshHUD();
            UpdateView(1f);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseMouse();
        }

        private void OnDisable() => ReleaseMouse();

        private static void CaptureMouse()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void ReleaseMouse()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (loading) return;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard?.tKey.wasPressedThisFrame == true) { Load(studioScene); return; }
            if (keyboard?.rKey.wasPressedThisFrame == true) { Load(gameObject.scene.name); return; }
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                ReleaseMouse();
                RefreshHUD();
            }
            if (Cursor.lockState != CursorLockMode.Locked && mouse?.leftButton.wasPressedThisFrame == true)
            {
                CaptureMouse();
                RefreshHUD();
            }
            if (keyboard?.iKey.wasPressedThisFrame == true && feet.enabled)
            {
                useIK = !useIK;
                feet.SetMode(useIK ? TestMode.StepIK : TestMode.FKOnly);
                RefreshHUD();
            }
            bool captured = Cursor.lockState == CursorLockMode.Locked;
            if (captured && mouse != null)
            {
                Vector2 motion = mouse.delta.ReadValue();
                yaw = Mathf.Repeat(yaw + motion.x * 0.16f, 360f);
                pitch = Mathf.Clamp(pitch - motion.y * 0.14f, 5f, 52f);
            }
            Move(captured ? keyboard : null, Time.deltaTime);
            CollectCoins();
        }

        private void Move(Keyboard keys, float dt)
        {
            Vector2 input = Vector2.zero;
            if (keys != null)
            {
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) input.y++;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) input.y--;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) input.x++;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) input.x--;
            }
            bool moving = input.sqrMagnitude > 0f;
            sprint.Step(moving,
                keys != null && (keys.leftShiftKey.wasPressedThisFrame || keys.rightShiftKey.wasPressedThisFrame),
                keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed));
            var body = player.transform;
            float desiredSpeed = 0f;
            if (moving)
            {
                Vector3 heading = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y).normalized;
                body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(heading), 420f * dt);
                desiredSpeed = (sprint.Active ? 2f : 1f) * Mathf.Clamp01(Vector3.Dot(body.forward, heading));
            }
            speed = Mathf.MoveTowards(speed, desiredSpeed, 6f * dt);
            Vector3 previous = body.position;
            Vector3 destination = SweepMovement(previous, body.forward * (speed * dt));
            destination.x = Mathf.Clamp(destination.x, -12.5f, 12.5f);
            destination.z = Mathf.Clamp(destination.z, -1f, 37.5f);
            destination.y = SandboxTerrain.CoinCourseRootHeight(destination.x, destination.z);
            body.position = destination;
            float distance = new Vector2(destination.x - previous.x, destination.z - previous.z).magnitude;
            if (distance <= 0.00001f)
            {
                idleTime += dt;
                player.Play("Idle", 0, Mathf.Repeat(idleTime / Mathf.Max(0.01f, gait.idleSeconds), 1f));
                feet.SetContactWeights(1f, 1f);
                return;
            }
            bool running = speed > 1.12f && gait.runSeconds > 0f;
            float stride = running ? gait.runSeconds * 2.5f : gait.walkSeconds;
            phase = Mathf.Repeat(phase + distance / Mathf.Max(0.01f, stride), 1f);
            player.Play(running ? "Run" : "Walk", 0, phase);
            feet.SetContactWeights(
                (running ? gait.leftRunStance : gait.leftStance).Evaluate(phase),
                (running ? gait.rightRunStance : gait.rightStance).Evaluate(phase));
        }

        internal static Vector3 SweepMovement(Vector3 start, Vector3 remaining)
        {
            Vector3 position = start;
            for (int pass = 0; pass < 2; pass++)
            {
                float distance = remaining.magnitude;
                if (distance < 0.0001f) break;
                Vector3 direction = remaining / distance;
                if (!Physics.CapsuleCast(position + Vector3.up * 0.28f, position + Vector3.up * 1.35f,
                    BodyRadius, direction, out RaycastHit hit, distance + ObstacleSkin,
                    1 << ObstacleLayer, QueryTriggerInteraction.Ignore))
                {
                    position += remaining;
                    break;
                }
                float travel = Mathf.Clamp(hit.distance - ObstacleSkin, 0f, distance);
                position += direction * travel;
                position.y = SandboxTerrain.CoinCourseRootHeight(position.x, position.z);
                Vector3 lateralNormal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                if (lateralNormal.sqrMagnitude < 0.5f) break;
                remaining = Vector3.ProjectOnPlane(direction * (distance - travel), lateralNormal);
            }
            return position;
        }

        private void CollectCoins()
        {
            Vector3 playerPosition = player.transform.position + Vector3.up * 0.56f;
            foreach (Transform coin in coins)
            {
                if (!coin.gameObject.activeSelf) continue;
                coin.Rotate(Vector3.up, 95f * Time.deltaTime, Space.World);
                if ((coin.position - playerPosition).sqrMagnitude > 0.55f * 0.55f) continue;
                coin.gameObject.SetActive(false);
                collected++;
                RefreshHUD();
            }
        }

        private void LateUpdate() => UpdateView(1f - Mathf.Exp(-10f * Time.deltaTime));

        private void UpdateView(float blend)
        {
            cameraFocus = Vector3.Lerp(cameraFocus, player.transform.position + Vector3.up * 1.12f, blend);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            view.transform.SetPositionAndRotation(cameraFocus - rotation * Vector3.forward * 3.8f, rotation);
        }

        private void RefreshHUD()
        {
            score.text = collected == coins.Length ? $"COURSE COMPLETE  ·  {collected}/{coins.Length} coins" :
                $"COIN COURSE  ·  {collected}/{coins.Length} coins";
            string mouseHelp = Cursor.lockState == CursorLockMode.Locked ? "Mouse to look" : "Click to resume mouse look";
            instructions.text = $"{mouseHelp}  ·  WASD / arrows to walk  ·  Shift to sprint\n" +
                $"STEP-IK {(useIK ? "ON" : "OFF")} [I]  ·  Restart [R]  ·  Return to benchmark [T]  ·  Release mouse [Esc]";
        }

        private void Load(string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) return;
            loading = true;
            ReleaseMouse();
            SceneManager.LoadSceneAsync(scene);
        }
    }
}

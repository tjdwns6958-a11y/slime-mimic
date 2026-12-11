using UnityEngine;

namespace Slime
{
    /// <summary>슬라임 이동. 카메라 방위각 기준 WASD, 가속 없이 즉시 반응, 평지(y 고정).</summary>
    [RequireComponent(typeof(CharacterController))]
    public class SlimeController : MonoBehaviour
    {
        public const float Speed = 3f;

        /// <summary>이동 입력 (x: 오른쪽, y: 화면 위). SlimeInput이나 테스트가 채운다.</summary>
        public Vector2 MoveInput;

        /// <summary>현재 이동 속도(m/초). 기본은 슬라임 속도, PlayerActor가 형태와 스킬에 맞춰 매 프레임 덮어쓴다.</summary>
        public float CurrentSpeed = Speed;

        CharacterController cc;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.radius = 0.5f;
            cc.height = 1.0f;
            cc.center = new Vector3(0f, 0.5f, 0f);
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            Vector2 input = Vector2.ClampMagnitude(MoveInput, 1f);
            if (input == Vector2.zero) return;

            float yaw = Mathf.Deg2Rad * WorldLayout.CameraYaw;
            var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            var right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 dir = right * input.x + forward * input.y;

            cc.Move(dir * (CurrentSpeed * dt));
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>월드 방향으로 가려는 입력을 만든다 (카메라 방위각을 되돌려 계산). 시험과 자동 시나리오용.</summary>
        public void SetWorldMove(Vector3 worldDir)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 1e-6f) { MoveInput = Vector2.zero; return; }
            worldDir.Normalize();
            float yaw = Mathf.Deg2Rad * WorldLayout.CameraYaw;
            var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            var right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            MoveInput = new Vector2(Vector3.Dot(worldDir, right), Vector3.Dot(worldDir, forward));
        }

        /// <summary>즉시 옮긴다 (CharacterController를 잠시 끈다). 자동 촬영과 시험용.</summary>
        public void Teleport(Vector3 position)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.position = position;
            cc.enabled = true;
        }

        public void ReturnToCheckpoint()
        {
            // CharacterController가 켜져 있으면 transform 대입이 덮어써지므로 잠시 끈다.
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.SetPositionAndRotation(WorldLayout.Checkpoint, Quaternion.LookRotation(Vector3.forward, Vector3.up));
            cc.enabled = true;
        }
    }
}

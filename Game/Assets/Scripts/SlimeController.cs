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

            cc.Move(dir * (Speed * dt));
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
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

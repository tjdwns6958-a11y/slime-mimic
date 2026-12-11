using UnityEngine;
using UnityEngine.InputSystem;

namespace Slime
{
    /// <summary>Slime.inputactions를 읽어 SlimeController에 전달한다. 1단계에서는 이동과 F1 복귀만 쓴다.</summary>
    [RequireComponent(typeof(SlimeController))]
    public class SlimeInput : MonoBehaviour
    {
        public InputActionAsset actions;

        SlimeController controller;
        InputAction move, debugReturn;

        void Awake()
        {
            controller = GetComponent<SlimeController>();
            if (actions == null) return;
            var map = actions.FindActionMap("Gameplay", true);
            move = map.FindAction("Move", true);
            debugReturn = map.FindAction("DebugReturn", true);
        }

        void OnEnable()
        {
            if (actions == null) return;
            actions.Enable();
            debugReturn.performed += OnDebugReturn;
        }

        void OnDisable()
        {
            if (actions == null) return;
            debugReturn.performed -= OnDebugReturn;
            actions.Disable();
        }

        void OnDebugReturn(InputAction.CallbackContext _) => controller.ReturnToCheckpoint();

        void Update()
        {
            if (move != null) controller.MoveInput = move.ReadValue<Vector2>();
        }
    }
}

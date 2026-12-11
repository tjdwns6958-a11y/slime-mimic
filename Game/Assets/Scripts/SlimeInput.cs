using UnityEngine;
using UnityEngine.InputSystem;

namespace Slime
{
    /// <summary>Slime.inputactions를 읽어 SlimeController와 PlayerActor에 전달한다. 이동, F1 복귀(1단계), 클릭·E·Q·F·F2·F3(3단계).</summary>
    [RequireComponent(typeof(SlimeController))]
    public class SlimeInput : MonoBehaviour
    {
        public InputActionAsset actions;

        SlimeController controller;
        PlayerActor actor;
        InputAction move, debugReturn, interact, mimic, release, skill1, debugUnderstanding, debugDamage, debugDuck;

        void Awake()
        {
            controller = GetComponent<SlimeController>();
            actor = GetComponent<PlayerActor>();
            if (actions == null) return;
            var map = actions.FindActionMap("Gameplay", true);
            move = map.FindAction("Move", true);
            debugReturn = map.FindAction("DebugReturn", true);
            interact = map.FindAction("Interact", false);
            mimic = map.FindAction("Mimic", false);
            release = map.FindAction("Release", false);
            skill1 = map.FindAction("Skill1", false);
            debugUnderstanding = map.FindAction("DebugUnderstanding", false);
            debugDamage = map.FindAction("DebugDamage", false);
            debugDuck = map.FindAction("DebugDuckUnderstanding", false);
        }

        void OnEnable()
        {
            if (actions == null) return;
            actions.Enable();
            debugReturn.performed += OnDebugReturn;
            Hook(interact, OnInteract); Hook(mimic, OnMimic); Hook(release, OnRelease);
            Hook(skill1, OnSkill); Hook(debugUnderstanding, OnDebugUnderstanding); Hook(debugDamage, OnDebugDamage); Hook(debugDuck, OnDebugDuck);
        }

        void OnDisable()
        {
            if (actions == null) return;
            debugReturn.performed -= OnDebugReturn;
            Unhook(interact, OnInteract); Unhook(mimic, OnMimic); Unhook(release, OnRelease);
            Unhook(skill1, OnSkill); Unhook(debugUnderstanding, OnDebugUnderstanding); Unhook(debugDamage, OnDebugDamage); Unhook(debugDuck, OnDebugDuck);
            actions.Disable();
        }

        static void Hook(InputAction a, System.Action<InputAction.CallbackContext> f) { if (a != null) a.performed += f; }
        static void Unhook(InputAction a, System.Action<InputAction.CallbackContext> f) { if (a != null) a.performed -= f; }

        // F1은 체력 0과 같은 복귀 경로 (PlayerActor가 있으면 세션을 거친다)
        void OnDebugReturn(InputAction.CallbackContext _)
        {
            if (actor != null) actor.DebugReturn(); else controller.ReturnToCheckpoint();
        }

        void OnInteract(InputAction.CallbackContext _)
        {
            if (actor != null && Mouse.current != null) actor.ClickAt(Mouse.current.position.ReadValue());
        }
        void OnMimic(InputAction.CallbackContext _) { if (actor != null) actor.TryMimic(); }
        void OnRelease(InputAction.CallbackContext _) { if (actor != null) actor.ReleaseMimic(); }
        void OnSkill(InputAction.CallbackContext _) { if (actor != null) actor.UseSkill(); }
        void OnDebugUnderstanding(InputAction.CallbackContext _) { if (actor != null) actor.DebugAddUnderstanding(); }
        void OnDebugDamage(InputAction.CallbackContext _) { if (actor != null) actor.DebugDamage(); }
        void OnDebugDuck(InputAction.CallbackContext _) { if (actor != null) actor.DebugDuckUnderstanding(); }

        void Update()
        {
            if (move != null) controller.MoveInput = move.ReadValue<Vector2>();
        }
    }
}

using System;
using System.Collections.Generic;

namespace Slime
{
    public enum SlimeState { Slime, Mimicking }

    /// <summary>해제 순간 한 몬스터의 상태: 거리와 시야가 닿았는지.</summary>
    public readonly struct ReleaseWitness
    {
        public readonly MonsterAI Monster;
        public readonly float Distance;
        public readonly bool HasSight;

        public ReleaseWitness(MonsterAI monster, float distance, bool hasSight)
        {
            Monster = monster; Distance = distance; HasSight = hasSight;
        }
    }

    /// <summary>
    /// 슬라임 상태(슬라임/모방 중)와 모방 시작·해제 전환 이벤트 (05절, 11-8). 순수 C#.
    /// 해제 이벤트가 적대감 부여와 목격 플래그 설정을 한곳(Release)에서 처리한다.
    /// 시작 동작 동안 형태는 슬라임이고 끝나는 순간 바뀐다. 동작 중 대상이 의심 이상이 되면 취소되고 해제 이벤트는 없다.
    /// </summary>
    public class SlimeStateMachine
    {
        readonly DataStore store;
        string pendingForm;
        float startTimer;

        public SlimeState State { get; private set; } = SlimeState.Slime;
        /// <summary>의심도 계산에 쓰는 현재 형태. 시작 동작 중에는 슬라임이다.</summary>
        public string Form { get; private set; } = Forms.Slime;
        public bool IsStartingMimic => pendingForm != null;

        /// <summary>시작 동작이 끝나 형태가 바뀐 순간 (새 형태 id).</summary>
        public event Action<string> MimicStarted;
        /// <summary>시작 동작이 취소됨 (해제 이벤트 아님).</summary>
        public event Action MimicCancelled;
        /// <summary>해제 이벤트 (강제 해제 여부). 처리가 모두 끝난 뒤 발생한다.</summary>
        public event Action<bool> Released;

        public SlimeStateMachine(DataStore store) { this.store = store; }

        /// <summary>모방 범위 안의 몬스터가 모두 평온일 때만 시작한다.</summary>
        public bool TryBeginMimic(string form, IReadOnlyList<MonsterAI> targetsInRange)
        {
            if (State == SlimeState.Mimicking || IsStartingMimic) return false;
            foreach (var m in targetsInRange) if (m.Stage != AlertStage.Calm) return false;
            pendingForm = form;
            startTimer = 0f;
            return true;
        }

        public void Tick(float dt, IReadOnlyList<MonsterAI> targetsInRange)
        {
            if (!IsStartingMimic) return;
            foreach (var m in targetsInRange)
            {
                if (m.Stage != AlertStage.Calm) { Cancel(); return; }
            }
            startTimer += dt;
            if (startTimer + 1e-4f >= store.Current.Tuning.mimicStartSeconds)
            {
                Form = pendingForm;
                pendingForm = null;
                State = SlimeState.Mimicking;
                MimicStarted?.Invoke(Form);
            }
        }

        /// <summary>
        /// 모방 해제(자발, 강제 공통). 목격자별로 적대감 부여와 목격 플래그를 처리한다.
        /// 모방 중이 아니면 아무 일도 없다 (시작 동작 중이면 동작만 취소).
        /// </summary>
        public bool Release(IEnumerable<ReleaseWitness> witnesses, bool forced)
        {
            if (IsStartingMimic) { Cancel(); return false; }
            if (State != SlimeState.Mimicking) return false;
            State = SlimeState.Slime;
            Form = Forms.Slime;
            foreach (var w in witnesses) w.Monster.OnMimicReleased(w.Distance, w.HasSight);
            Released?.Invoke(forced);
            return true;
        }

        /// <summary>체크포인트 복귀: 이벤트 없이 슬라임으로 되돌린다 (몬스터는 함께 초기화되므로 목격자 처리가 없다).</summary>
        public void ResetToSlime()
        {
            pendingForm = null;
            startTimer = 0f;
            State = SlimeState.Slime;
            Form = Forms.Slime;
        }

        void Cancel()
        {
            pendingForm = null;
            startTimer = 0f;
            MimicCancelled?.Invoke();
        }
    }
}

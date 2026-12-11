using System;
using System.Collections.Generic;

namespace Slime
{
    /// <summary>
    /// 플레이어 쪽 규칙을 한곳에 묶는 순수 C# 클래스 (3단계). 체력, 이해도, 슬라임 상태(모방), 포자 회복, 체크포인트 복귀.
    /// 씬 연결(PlayerActor)은 입력과 감지 결과를 여기에 넘기기만 한다.
    /// 체력 0 복귀와 1단계 F1 복귀는 ReturnToCheckpoint 한 경로를 쓴다.
    /// </summary>
    public class GameSession
    {
        readonly DataStore store;
        bool firstMimicDone;

        public PlayerHealth Health { get; }
        public UnderstandingStore Understanding { get; }
        public SlimeStateMachine Machine { get; }
        public SporeHeal Spore { get; }
        public MonsterGroup Monsters { get; }

        /// <summary>해제 순간 몬스터별 거리와 시야 정보를 만들어 주는 쪽 (씬 연결이 채운다). 없으면 목격자 없음.</summary>
        public Func<IEnumerable<ReleaseWitness>> WitnessProvider;

        /// <summary>체크포인트 복귀 처리가 끝난 뒤. 씬 연결이 플레이어를 체크포인트로 옮긴다.</summary>
        public event Action ReturnedToCheckpoint;
        /// <summary>첫 모방이 완료된 직후 한 번 (종 id). 11-2의 ❓ 스크립트 이벤트. 의심도 지표에는 세지 않는다.</summary>
        public event Action<string> FirstMimicEvent;

        public GameSession(DataStore store)
        {
            this.store = store;
            Health = new PlayerHealth(store);
            Understanding = new UnderstandingStore(store);
            Machine = new SlimeStateMachine(store);
            Spore = new SporeHeal(store, Understanding, Health);
            Monsters = new MonsterGroup();
            Health.Died += ReturnToCheckpoint;
            Machine.MimicStarted += form =>
            {
                if (firstMimicDone) return;
                firstMimicDone = true;
                FirstMimicEvent?.Invoke(form);
            };
        }

        public void AddMonster(MonsterAI m) => Monsters.Add(m);

        /// <summary>현재 이동 속도(m/초): 형태의 이동 속도 x 포자 회복 중 배율. 슬라임은 tuning.slimeSpeed, 모방 형태는 종 moveSpeed.</summary>
        public float CurrentSpeed
        {
            get
            {
                var d = store.Current;
                float baseSpeed = d.Tuning.slimeSpeed;
                if (Machine.Form != Forms.Slime)
                {
                    var sp = d.GetSpecies(Machine.Form);
                    if (sp != null) baseSpeed = sp.moveSpeed;
                }
                return baseSpeed * Spore.SpeedMultiplier;
            }
        }

        /// <summary>
        /// 모방 시작. 가장 가까운 개체(범위 4m 안, 호출하는 쪽이 고른다)의 종을 대상으로,
        /// 이해도 10% 이상, 체력이 강제 해제 비율 이상, 범위 안 몬스터가 모두 평온일 때만 시작 동작에 들어간다.
        /// </summary>
        public bool TryStartMimic(MonsterAI nearest, IReadOnlyList<MonsterAI> inRange)
        {
            if (nearest == null) return false;
            if (nearest.Species.unmimickable) return false;
            if (!Understanding.CanMimic(nearest.SpeciesId)) return false;
            if (Health.BelowForceRelease) return false;
            return Machine.TryBeginMimic(nearest.SpeciesId, inRange);
        }

        /// <summary>모방 중 스킬 1 (F). 지금은 버섯 포자 회복만.</summary>
        public bool TryUseSkill() => Machine.State == SlimeState.Mimicking && Spore.TryStart(Machine.Form);

        /// <summary>해제(Q 또는 강제). 시작 동작 중이면 동작만 취소되고 false.</summary>
        public bool Release(bool forced = false)
        {
            Spore.Cancel();
            IEnumerable<ReleaseWitness> witnesses = WitnessProvider != null ? WitnessProvider() : Array.Empty<ReleaseWitness>();
            return Machine.Release(witnesses, forced);
        }

        /// <summary>한 틱. inRange는 지금 모방 범위(4m) 안의 몬스터들.</summary>
        public void Tick(float dt, IReadOnlyList<MonsterAI> inRange)
        {
            Machine.Tick(dt, inRange);
            Health.Tick(dt, Machine.State == SlimeState.Slime);
            Spore.Tick(dt);
            // 모방 중이거나 시작 동작 중에 30% 미만이면 강제 해제 (시작 동작 중에는 취소만, 해제 이벤트 없음)
            if ((Machine.State == SlimeState.Mimicking || Machine.IsStartingMimic) && Health.BelowForceRelease) Release(true);
        }

        /// <summary>체크포인트 복귀: 체력 가득, 슬라임으로, 모든 몬스터 의심도·단계 초기화. 이해도는 유지한다.</summary>
        public void ReturnToCheckpoint()
        {
            Spore.Cancel();
            Machine.ResetToSlime();
            Health.RestoreFull();
            foreach (var m in Monsters.Members) m.ResetToCalm();
            ReturnedToCheckpoint?.Invoke();
        }
    }
}

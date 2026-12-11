using System;
using System.Collections.Generic;

namespace Slime
{
    /// <summary>
    /// 종별 이해도(0~100 연속값) 저장소 (02-핵심규칙.md 2-5, 11-4). 순수 C#.
    /// 관찰(연속 N초마다 +gain, 개체와 종 상한), 클릭(대상당 1회), 직접 추가(디버그·퀘스트)로 오르고 절대 내려가지 않는다.
    /// 체크포인트 복귀와 재생성은 이 저장소를 건드리지 않는다. 해금은 understanding.json 임계값 표로 판정한다.
    /// </summary>
    public class UnderstandingStore
    {
        const float Eps = 1e-4f;
        readonly DataStore store;
        readonly Dictionary<string, float> percent = new Dictionary<string, float>();
        readonly Dictionary<string, float> observedBySpecies = new Dictionary<string, float>();
        readonly Dictionary<string, float> observedByIndividual = new Dictionary<string, float>();
        readonly Dictionary<string, float> observeTimer = new Dictionary<string, float>();
        readonly HashSet<string> clicked = new HashSet<string>();
        readonly HashSet<string> unlocked = new HashSet<string>();

        /// <summary>(종, 해금 이름) 새로 해금될 때 한 번.</summary>
        public event Action<string, string> Unlocked;
        /// <summary>(종, 이전 값, 새 값)</summary>
        public event Action<string, float, float> Changed;

        public UnderstandingStore(DataStore store) { this.store = store; }

        public float Get(string speciesId) => percent.TryGetValue(speciesId, out var v) ? v : 0f;

        public bool IsUnlocked(string speciesId, string unlock) => unlocked.Contains(speciesId + ":" + unlock);

        /// <summary>해금 이름이 풀리는 이해도(%)를 understanding.json 표에서 읽는다. 없으면 -1.</summary>
        public float UnlockPercent(string speciesId, string unlock)
        {
            var sp = store.Current.GetSpecies(speciesId);
            return sp == null ? -1f : store.Current.Understanding.UnlockPercent(sp.understandingTableId, unlock);
        }

        /// <summary>모방 가능: 이해도가 tuning의 mimicUnlockPercent 이상.</summary>
        public bool CanMimic(string speciesId) => Get(speciesId) + Eps >= store.Current.Tuning.mimicUnlockPercent;

        /// <summary>
        /// 관찰 한 틱. observing이 거짓이면 연속 시간이 0으로 돌아간다. 연속으로 observeSeconds가 차면 observeGain을 더한다
        /// (개체당, 종당 상한 안에서만). 이번 틱에 실제로 오른 양을 돌려준다.
        /// </summary>
        public float Observe(string speciesId, string individualId, float dt, bool observing)
        {
            if (!observing) { observeTimer[individualId] = 0f; return 0f; }
            var t = store.Current.Tuning;
            observeTimer.TryGetValue(individualId, out float timer);
            timer += dt;
            float gained = 0f;
            while (timer + Eps >= t.observeSeconds)
            {
                timer -= t.observeSeconds;
                observedByIndividual.TryGetValue(individualId, out float ind);
                observedBySpecies.TryGetValue(speciesId, out float sp);
                float gain = Math.Min(t.observeGain, Math.Min(t.observePerIndividualMax - ind, t.observePerSpeciesMax - sp));
                if (gain <= 0f) continue;
                observedByIndividual[individualId] = ind + gain;
                observedBySpecies[speciesId] = sp + gain;
                gained += Add(speciesId, gain);
            }
            observeTimer[individualId] = Math.Max(0f, timer);
            return gained;
        }

        /// <summary>이 개체를 이미 클릭했는가 (윤곽선 강조는 아직 안 클릭한 개체에만).</summary>
        public bool HasClicked(string speciesId, string targetId) => clicked.Contains(speciesId + "/" + targetId);

        /// <summary>생태 발견 클릭. 거리 안이고 시야 안일 때만, 대상 한 곳당 1회.</summary>
        public bool TryClick(string speciesId, string targetId, float distance, bool inSight)
        {
            var t = store.Current.Tuning;
            if (!inSight || distance > t.clickDistance + Eps) return false;
            if (!clicked.Add(speciesId + "/" + targetId)) return false;
            Add(speciesId, t.clickGain);
            return true;
        }

        /// <summary>직접 더한다 (디버그, 퀘스트). 0~100으로 자르고 실제로 오른 양을 돌려준다.</summary>
        public float Add(string speciesId, float amount)
        {
            if (amount <= 0f) return 0f;
            float old = Get(speciesId);
            float now = Math.Min(100f, old + amount);
            percent[speciesId] = now;
            var sp = store.Current.GetSpecies(speciesId);
            var table = sp == null ? null : store.Current.Understanding.Get(sp.understandingTableId);
            if (table != null)
            {
                foreach (var e in table.entries)
                    if (now + Eps >= e.percent && unlocked.Add(speciesId + ":" + e.unlock))
                        Unlocked?.Invoke(speciesId, e.unlock);
            }
            if (now != old) Changed?.Invoke(speciesId, old, now);
            return now - old;
        }
    }
}

namespace Slime
{
    /// <summary>
    /// 오리 대화창 읽기 (04c 4-7, 이해도 30% 패시브). 표시 조건과 단계별 문구를 한곳에 둔다.
    /// 문구는 그 오리의 현재 단계를 한국어 한 줄로 말한다.
    /// </summary>
    public static class DuckDialogue
    {
        public const string SpeciesId = "duck";
        public const string UnlockId = "read_dialogue";

        /// <summary>오리 형태이고 오리 이해도 30%(해금 표) 이상이며, 대상이 dialogueReadDistance 안에 있고 시야가 막히지 않았을 때만 보인다.</summary>
        public static bool CanRead(string playerForm, UnderstandingStore understanding, Tuning tuning, float distance, bool lineClear)
        {
            if (playerForm != SpeciesId) return false;
            if (!understanding.IsUnlocked(SpeciesId, UnlockId)) return false;
            return lineClear && distance <= tuning.dialogueReadDistance + 1e-4f;
        }

        public static string Line(AlertStage stage)
        {
            switch (stage)
            {
                case AlertStage.Suspicious: return "저 녀석 뭔가 이상한데";
                case AlertStage.Alert: return "가까이 가서 확인해 보자";
                case AlertStage.Hostile: return "다들 모여! 침입자다";
                case AlertStage.Searching: return "어디 숨었지?";
                default: return "꽥꽥";
            }
        }
    }
}

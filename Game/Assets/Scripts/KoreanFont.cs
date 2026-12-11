using UnityEngine;

namespace Slime
{
    /// <summary>한글이 나오는 OS 글꼴 (기본 내장 글꼴에는 한글이 없다). Windows의 맑은 고딕을 우선으로 찾는다.</summary>
    public static class KoreanFont
    {
        static Font font;

        public static Font Get()
        {
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "NanumGothic", "Arial Unicode MS" }, 48);
            return font;
        }
    }
}

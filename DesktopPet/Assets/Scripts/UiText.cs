using System.Text;

/// <summary>
/// 點陣字 Cubic 11 常見缺字／破框字元清洗。
/// 所有經 DemonUI 畫出的字都會過這裡；面板標籤另外維持短句。
/// </summary>
public static class UiText
{
    static readonly string[] From =
    {
        "……", "…", "‥",
        "↑", "↓", "→", "←",
        "※", "★", "☆", "♪", "♫",
        "｜", "‖", "／", "＼", "—", "–", "〜", "～",
        "・", "･", "×", "÷", "＋", "－", "±",
        "≥", "≤", "≠", "∞",
        "【", "】", "「", "」", "『", "』", "（", "）", "《", "》", "〔", "〕",
        "　", "＃", "＠", "＆", "％", "＿", "＾", "｀", "＂", "＇", "￥",
    };
    static readonly string[] To =
    {
        "...", "...", "..",
        "+", "-", "->", "<-",
        "*", "*", "*", "", "",
        "|", "|", "/", "/", "-", "-", "~", "~",
        ".", ".", "x", "/", "+", "-", "+-",
        ">=", "<=", "!=", "inf",
        "[", "]", "'", "'", "'", "'", "(", ")", "<", ">", "[", "]",
        " ", "#", "@", "&", "%", "_", "^", "`", "\"", "'", "Y",
    };

    public static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new StringBuilder(s);
        for (int i = 0; i < From.Length; i++)
            sb.Replace(From[i], To[i]);
        return sb.ToString();
    }
}

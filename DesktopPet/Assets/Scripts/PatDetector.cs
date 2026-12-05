using UnityEngine;

/// <summary>摸頭偵測：滑鼠在頭上來回移動夠多，就算摸一下（持續摸會一直觸發）。</summary>
public class PatDetector
{
    float acc, lastX = float.NaN;

    /// <param name="p">滑鼠位置（任何座標系都可以）</param>
    /// <param name="onHead">滑鼠是不是在頭上</param>
    public bool Rub(Vector2 p, bool onHead, float dt)
    {
        if (!onHead) { acc = Mathf.Max(0, acc - dt * 300); lastX = float.NaN; return false; }
        if (!float.IsNaN(lastX)) acc += Mathf.Abs(p.x - lastX);
        lastX = p.x;
        acc = Mathf.Max(0, acc - dt * 50);
        if (acc > 90) { acc = 40; return true; }
        return false;
    }
}

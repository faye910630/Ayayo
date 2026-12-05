"""睡姿（參考朵莉姆的作法）：側躺、頭在左邊枕在枕頭上，床墊以下不畫；被子沿著她的身體輪廓往上多蓋 2 格，
從脖子蓋到床尾，只露出頭。輸出（都和床同尺寸 160×84、同原點）：
  sleep_her.png       躺著的她（正面立繪轉 90°、睡臉、床墊以下裁掉）
  bed_quilt0..4.png   被子拉上來的過程（0 = 還沒蓋，4 = 蓋好）
用法：python make_sleep_pose.py <Resources/Ayayo>"""
import sys
from PIL import Image
R = sys.argv[1]
W, H = 160, 84
MT = 44                  # 床墊頂（和 make_bed.py 一樣）
OX, OY = 136, MT - 14    # 她的腳底中心（轉 90° 前的畫布底部中央）在床圖上的位置
R1 = (176, 28, 40, 255); R2 = (118, 14, 28, 255); R3 = (226, 74, 70, 255)
GD = (230, 168, 80, 255); CUFF = (236, 214, 196, 255); LINE = (40, 8, 14, 255)

fig = Image.new("RGBA", (120, 120))
for l in ["head_outline", "body_idle", "head", "sleepface", "hair"]:
    fig.alpha_composite(Image.open(f"{R}/front/{l}.png").convert("RGBA"))
rot = fig.rotate(90, expand=True)          # 逆時針：頭朝左，腳底中心 (60,120) → (120,60)
her = Image.new("RGBA", (W, H))
her.alpha_composite(rot, (OX - 120, OY - 60))
a = her.load()
for y in range(MT + 1, H):                 # 床墊以下不畫（像躺進床裡）
    for x in range(W): a[x, y] = (0, 0, 0, 0)
her.save(f"{R}/room/sleep_her.png")

# 被子輪廓：脖子（頭的右緣）到床尾
neck = OX - 120 + 50                       # 立繪第 50 列附近是脖子
x0, x1 = neck - 2, 146
mat = MT
tops = {}
for x in range(x0, x1):
    col = [y for y in range(0, mat) if a[x, y][3] > 0] if x < W else []
    tops[x] = col[0] if col else mat - 3
xs = sorted(tops)
hi = {x: min(tops[k] for k in xs if abs(k - x) <= 6) for x in xs}
avg = {x: sum(hi[k] for k in xs if abs(k - x) <= 3) / sum(1 for k in xs if abs(k - x) <= 6) for x in xs}
for f in range(5):
    frac = f / 4
    q = Image.new("RGBA", (W, H)); b = q.load()
    if frac > 0:
        for i, x in enumerate(xs):
            full = min(avg[x], hi[x]) - 2
            top = max(int(round(mat - (mat - full) * frac)), 0)
            for y in range(top, mat + 6): b[x, y] = R1
            b[x, top] = LINE
            if top + 1 < mat + 6: b[x, top + 1] = R3
            b[x, mat + 6] = GD
            if x % 2 == 0: b[x, mat + 4] = R2
            if i < 3:                                  # 翻摺的被緣
                for y in range(top + 1, mat + 5): b[x, y] = CUFF
        for x in (xs[0], xs[-1]):
            for y in range(0, mat + 7):
                if b[x, y][3]: b[x, y] = LINE
        for k, x in enumerate(xs[6:-3:7]):             # 被子上的小鱗紋
            y = min(max(int(round(mat - (mat - (min(avg[x], hi[x]) - 2)) * frac)), 0) + 4 + (k % 2) * 2, mat + 2)
            for dx, dy in ((0, 0), (1, 1), (-1, 1)):
                if b[x + dx, y + dy][3]: b[x + dx, y + dy] = R2
    q.save(f"{R}/room/bed_quilt{f}.png")
print("neck", neck)

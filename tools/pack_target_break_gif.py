"""Pack the bullseye-break GIF into a 3x3 spritesheet PNG for CoreEssentials.

Source: "Animated Bullseye Target Breakup.gif" (512x350, 9 frames, 90 ms).
The GIF carries real transparency, so frames are composited onto transparent
black and pasted as-is — no keying. If a future opaque variant shows up, the
packer falls back to the old near-neutral flood-fill keying.

Sheet rows are in frame order. Output:
Content/Sprites/target_break_sheet.png (1536x1050), 3x3 frames of 512x350.
"""
from collections import deque
from math import ceil, sqrt
from pathlib import Path

from PIL import Image

SOURCE = Path(r"c:\Users\HalEl\Downloads\Animated Bullseye Target Breakup.gif")
OUTPUT = Path(r"C:\repo\ShootingGallery\ShootingGallery\Content\Sprites\target_break_sheet.png")
# Near-neutral backdrop threshold (channel spread) for the opaque fallback only.
NEUTRAL_SPREAD = 12
BRIGHTNESS = 238


def load_frame(anim: Image.Image, index: int) -> Image.Image:
    """Return frame `index` as RGBA, composited onto transparent black."""
    anim.seek(index)
    return anim.convert("RGBA")


def key_background(frame: Image.Image) -> Image.Image:
    """Fallback for opaque GIFs: flood-fill from the borders and key
    near-neutral flood pixels transparent, then key any remaining bright
    near-neutral pixel. Saturated/textured target art blocks the fill."""
    w, h = frame.size
    px = frame.load()
    visited = bytearray(w * h)
    queue: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            queue.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            queue.append((x, y))
    while queue:
        x, y = queue.popleft()
        idx = y * w + x
        if visited[idx]:
            continue
        visited[idx] = 1
        r, g, b, _ = px[x, y]
        if max(r, g, b) - min(r, g, b) <= NEUTRAL_SPREAD:
            px[x, y] = (r, g, b, 0)
            if x > 0:
                queue.append((x - 1, y))
            if x + 1 < w:
                queue.append((x + 1, y))
            if y > 0:
                queue.append((x, y - 1))
            if y + 1 < h:
                queue.append((x, y + 1))
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a and min(r, g, b) >= BRIGHTNESS and max(r, g, b) - min(r, g, b) <= NEUTRAL_SPREAD:
                px[x, y] = (r, g, b, 0)
    return frame


def main() -> None:
    anim = Image.open(SOURCE)
    fw, fh = anim.size
    columns = ceil(sqrt(anim.n_frames))
    rows = ceil(anim.n_frames / columns)

    frames = [load_frame(anim, i) for i in range(anim.n_frames)]
    transparent_fraction = sum(
        1 for f in frames for a in f.getdata() if a[3] == 0
    ) / (len(frames) * fw * fh)
    if transparent_fraction < 0.05:
        print(f"no native alpha ({transparent_fraction:.1%}); falling back to near-neutral keying")
        frames = [key_background(f) for f in frames]

    sheet = Image.new("RGBA", (fw * columns, fh * rows), (0, 0, 0, 0))
    for i, cell in enumerate(frames):
        sheet.paste(cell, ((i % columns) * fw, (i // columns) * fh), cell)

    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUTPUT)
    print(f"wrote {OUTPUT} ({sheet.size[0]}x{sheet.size[1]}, {columns}x{rows} frames of {fw}x{fh})")


if __name__ == "__main__":
    main()

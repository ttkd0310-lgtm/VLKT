"""Gói data/raw cho bản điện thoại: bỏ thứ game không đọc, thu nhỏ ảnh trong model.

    python tools/mobile/pack_phone_data.py <data/raw> <data-raw.cfb> [giây tối đa]

Hết giờ thì dừng gọn; chạy lại cùng lệnh sẽ làm tiếp phần còn thiếu cho tới khi in "XONG".
Kết quả là file zip (đuôi .cfb, xem MobileBoot.cs). Chứa dữ liệu trích từ map gốc nên KHÔNG đưa lên git.
"""
import io
import json
import os
import struct
import sys
import time
import zipfile
from concurrent.futures import ProcessPoolExecutor

from PIL import Image

MAX_SIDE = 512
# models-semi là DDS nén BC, GPU điện thoại không đọc được; phần còn lại chỉ công cụ trên PC dùng.
SKIP_DIRS = {"textures/models-semi", "cast-traces", "sandbox-dump"}
SKIP_EXT = {".j", ".mjs", ".blp", ".dds"}
SHRINK_DIRS = ("textures/semi/", "vfx/")
STORED_EXT = {".png", ".mp3", ".ogg", ".jpg"}


def shrink_png(data, palette):
    im = Image.open(io.BytesIO(data))
    big = max(im.size) > MAX_SIDE
    if not big and not palette:
        return data
    if im.mode not in ("RGB", "RGBA"):
        im = im.convert("RGBA")
    if big:
        k = MAX_SIDE / max(im.size)
        im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    if palette:
        im = im.quantize(256, method=Image.Quantize.FASTOCTREE if im.mode == "RGBA" else Image.Quantize.MEDIANCUT)
    out = io.BytesIO()
    im.save(out, "PNG", compress_level=6)
    return out.getvalue() if big or out.tell() < len(data) else data


def shrink_glb(data, palette):
    size = struct.unpack_from("<I", data, 12)[0]
    doc = json.loads(data[20:20 + size])
    if len(doc.get("buffers", [])) != 1 or not doc.get("images"):
        return data
    start = 20 + size + 8
    images = {i["bufferView"] for i in doc["images"] if i.get("mimeType") == "image/png" and "bufferView" in i}
    body = bytearray()
    for index, view in enumerate(doc["bufferViews"]):
        at = start + view.get("byteOffset", 0)
        part = data[at:at + view["byteLength"]]
        if index in images:
            part = shrink_png(part, palette)
        view["byteOffset"], view["byteLength"] = len(body), len(part)
        body += part
        body += b"\0" * (-len(body) % 4)
    doc["buffers"][0]["byteLength"] = len(body)
    head = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    head += b" " * (-len(head) % 4)
    return (struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(head) + 8 + len(body))
            + struct.pack("<I4s", len(head), b"JSON") + head
            + struct.pack("<I4s", len(body), b"BIN\0") + body)


def convert(job):
    root, rel = job
    with open(os.path.join(root, rel), "rb") as f:
        data = f.read()
    ext = os.path.splitext(rel)[1].lower()
    if ext == ".glb":
        # Hiệu ứng có dải màu mờ dần, giảm còn 256 màu sẽ thấy vằn.
        data = shrink_glb(data, palette=not rel.startswith("vfx/"))
    elif ext == ".png" and rel.startswith(SHRINK_DIRS):
        data = shrink_png(data, palette=False)
    return rel, data


def wanted(root):
    for folder, dirs, files in os.walk(root):
        rel = os.path.relpath(folder, root).replace(os.sep, "/")
        rel = "" if rel == "." else rel + "/"
        dirs[:] = sorted(d for d in dirs if rel + d not in SKIP_DIRS)
        for name in sorted(files):
            if os.path.splitext(name)[1].lower() not in SKIP_EXT:
                yield rel + name


def main():
    root, target = sys.argv[1:3]
    limit = float(sys.argv[3]) if len(sys.argv) > 3 else float("inf")
    t0 = time.time()
    with zipfile.ZipFile(target, "a", zipfile.ZIP_DEFLATED, compresslevel=6) as out:
        done = set(out.namelist())
        jobs = [(root, rel) for rel in wanted(root) if rel not in done]
        with ProcessPoolExecutor() as pool:
            for at in range(0, len(jobs), 100):
                if time.time() - t0 > limit:
                    print(f"TẠM DỪNG, còn {len(jobs) - at} file", flush=True)
                    return
                for rel, data in pool.map(convert, jobs[at:at + 100], chunksize=4):
                    kind = zipfile.ZIP_STORED if os.path.splitext(rel)[1].lower() in STORED_EXT else zipfile.ZIP_DEFLATED
                    out.writestr(zipfile.ZipInfo(rel, (2020, 1, 1, 0, 0, 0)), data, kind)
        entries = out.infolist()
    print(f"XONG {len(entries)} file, giải nén {sum(e.file_size for e in entries) >> 20} MB, gói {os.path.getsize(target) >> 20} MB")


if __name__ == "__main__":
    main()

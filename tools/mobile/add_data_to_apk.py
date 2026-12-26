"""Chèn gói dữ liệu vào APK đã xuất rồi ký lại.

    python tools/mobile/add_data_to_apk.py <khung.apk> <data-raw.cfb> <ra.apk> <apksigner.jar> <keystore>

Nhờ vậy APK khung dựng được ở máy không có data/raw. Luôn dùng cùng một keystore:
khác khoá thì điện thoại bắt gỡ bản cũ và mất nhân vật.
"""
import os
import shutil
import struct
import subprocess
import sys
import zipfile

ENTRY = "assets/goi/data-raw.cfb"


def main():
    base, pack, target, signer, keystore = sys.argv[1:6]
    unsigned = target + ".chua-ky"
    shutil.copyfile(base, unsigned)
    with zipfile.ZipFile(unsigned, "a") as apk:
        if ENTRY in apk.namelist():
            sys.exit(f"{base} đã có sẵn {ENTRY}")
        info = zipfile.ZipInfo(ENTRY, (2020, 1, 1, 0, 0, 0))   # lưu không nén để Android đọc thẳng từng đoạn
        # Android cần file không nén bắt đầu ở bội số của 4: chèn thêm vài byte vào phần extra (thẻ 0xD935 như zipalign).
        pad = -(apk.start_dir + 30 + len(ENTRY) + 4) % 4
        info.extra = struct.pack("<HH", 0xD935, pad) + b"\0" * pad
        with open(pack, "rb") as src, apk.open(info, "w", force_zip64=False) as dst:
            shutil.copyfileobj(src, dst, 1 << 22)
    subprocess.run(["java", "-jar", signer, "sign", "--ks", keystore, "--ks-pass", "pass:android",
                    "--v4-signing-enabled", "false", "--out", target, unsigned], check=True)
    os.remove(unsigned)
    print("XONG", target)


if __name__ == "__main__":
    main()

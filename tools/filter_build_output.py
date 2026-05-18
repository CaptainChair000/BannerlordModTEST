"""
filter_build_output.py
----------------------
MSBuild çıktısını filtreler: sadece hata, uyarı, deploy ve özet satırlarını gösterir.
200+ satırlık build çıktısını okunabilir hale getirir.

Kullanım:
    powershell ... | python tools/filter_build_output.py
    python tools/filter_build_output.py < build_output.txt
    python tools/filter_build_output.py build_output.txt
"""

import sys
import re

PATTERNS = [
    r'error\s+[A-Z]+\d+',   # CS0104, MSB1234 gibi hata kodları
    r'^\s*error\b',          # genel error satırları
    r'warning\s+[A-Z]+\d+', # warning kodları
    r'\[deploy\]',           # deploy.ps1 çıktısı
    r'Build succeeded',
    r'Build FAILED',
    r'^\s*\d+ Error',        # "1 Error(s)"
    r'^\s*\d+ Warning',      # "1 Warning(s)"
    r'Time Elapsed',
]

compiled = [re.compile(p, re.IGNORECASE) for p in PATTERNS]

def is_relevant(line):
    return any(p.search(line) for p in compiled)

def main():
    if len(sys.argv) > 1:
        with open(sys.argv[1], encoding='utf-8', errors='replace') as f:
            lines = f.readlines()
    else:
        lines = sys.stdin.readlines()

    total = len(lines)
    filtered = [l.rstrip() for l in lines if is_relevant(l)]

    print(f"[filter] {total} satırdan {len(filtered)} satır gösteriliyor\n")
    for line in filtered:
        print(line)

if __name__ == '__main__':
    main()

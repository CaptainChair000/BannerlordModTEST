"""
dedup_log.py — Art arda tekrar eden satırları sıkıştırır.
Kullanım: python tools/dedup_log.py <log_dosyasi> [--head N]
"""
import sys
import re

def main():
    args = sys.argv[1:]
    head = None
    if '--head' in args:
        i = args.index('--head')
        head = int(args[i + 1])
        args = [a for j, a in enumerate(args) if j != i and j != i + 1]

    if not args:
        print("Kullanım: python dedup_log.py <dosya> [--head N]")
        sys.exit(1)

    path = args[0]
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')

    # Timestamp prefix'ini sil (karşılaştırma için)
    ts_re = re.compile(r'^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d+\s*\|?\s*')

    with open(path, encoding='utf-8', errors='replace') as f:
        lines = f.readlines()

    out = []
    prev_bare = None
    count = 1
    prev_line = None

    for raw in lines:
        line = raw.rstrip()
        bare = ts_re.sub('', line).strip()

        if bare == prev_bare:
            count += 1
        else:
            if prev_bare is not None:
                suffix = f'  [x{count}]' if count > 1 else ''
                out.append(prev_line + suffix)
            prev_bare = bare
            prev_line = line
            count = 1

    if prev_bare is not None:
        suffix = f'  [x{count}]' if count > 1 else ''
        out.append(prev_line + suffix)

    if head:
        out = out[:head]

    print(f'[dedup] {len(lines)} satır → {len(out)} satır (head={head or "tümü"})\n')
    for l in out:
        print(l)

if __name__ == '__main__':
    main()

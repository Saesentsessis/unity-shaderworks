import os, sys, zipfile

folder = sys.argv[1]
rows = []
for name in sorted(os.listdir(folder)):
    if not name.endswith('.apk'):
        continue
    path = os.path.join(folder, name)
    with zipfile.ZipFile(path) as z:
        def entry(suffix):
            for info in z.infolist():
                if info.filename.endswith(suffix):
                    return info
            return None
        lib = entry('arm64-v8a/libil2cpp.so')
        meta = entry('global-metadata.dat')
        rows.append((name[:-4], os.path.getsize(path),
                     lib.file_size if lib else 0, lib.compress_size if lib else 0,
                     meta.file_size if meta else 0, meta.compress_size if meta else 0))

print(f"{'build':<18}{'apk':>12}{'libil2cpp':>12}{'(zip)':>10}{'metadata':>11}{'(zip)':>10}")
for r in rows:
    print(f"{r[0]:<18}{r[1]:>12}{r[2]:>12}{r[3]:>10}{r[4]:>11}{r[5]:>10}")

base = {r[0].split('_')[0]: r for r in rows if r[0].endswith('_none')}
print()
for r in rows:
    level = r[0].split('_')[0]
    if r[0].endswith('_none') or level not in base:
        continue
    b = base[level]
    print(f"{r[0]:<18} vs none: apk {r[1]-b[1]:+} B, libil2cpp {r[2]-b[2]:+} B ({r[3]-b[3]:+} zipped), metadata {r[4]-b[4]:+} B")

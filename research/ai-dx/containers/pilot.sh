#!/usr/bin/env bash
set -euo pipefail
trap 'printf "Pilot step failed at line %d\n" "$LINENO" >&2' ERR

mode=$1
if [[ $mode == probe ]]; then
    cpu=$2
    memory=$3
    processes=$4
    scratch=$5
    private_path=$6
    [[ $(id -u) == 65532 ]]
    grep -Eq '^NoNewPrivs:[[:space:]]+1$' /proc/self/status
    grep -Eq '^CapEff:[[:space:]]+0+$' /proc/self/status
    [[ $(ls -1 /sys/class/net) == lo ]]
    [[ $(wc -l </proc/net/route) == 1 ]]
    read -r quota period </sys/fs/cgroup/cpu.max
    [[ $quota =~ ^[0-9]+$ && $period =~ ^[0-9]+$ ]]
    (( period > 0 && quota == cpu * period ))
    [[ $(cat /sys/fs/cgroup/memory.max) == "$memory" ]]
    [[ $(cat /sys/fs/cgroup/memory.swap.max) == 0 ]]
    [[ $(cat /sys/fs/cgroup/pids.max) == "$processes" ]]
    [[ $(df -B1 --output=size /scratch | tail -1 | tr -d ' ') == "$scratch" ]]
    [[ $(df -B1 --output=size /tmp | tail -1 | tr -d ' ') == 67108864 ]]
    shm=$(df -B1 --output=size /dev/shm | tail -1 | tr -d ' ')
    (( shm > 0 && shm <= 67108864 ))
    for mount in / /input /feed; do
        awk -v mount="$mount" '$2 == mount && $4 ~ /(^|,)ro(,|$)/ { found = 1 } END { exit !found }' /proc/mounts
    done
    [[ ! -e "$private_path" && ! -e /run/user/1001/podman/podman.sock && ! -e /var/run/docker.sock ]]
    if touch /input/write /feed/write 2>/dev/null; then exit 1; fi
    [[ ! -e /input/write && ! -e /feed/write ]]
    if touch /rootfs-write 2>/dev/null; then exit 1; fi
    touch /scratch/writable
    [[ ${HOME:-} == /scratch/home ]]
    [[ -z ${GITHUB_TOKEN:-} && -z ${ACTIONS_RUNTIME_TOKEN:-} ]]
    command -v curl >/dev/null
    printf 'confinement-ok\n'
    exit
fi

sdk=$2
version=$3
input=${4:-}
# The mounted filesystems bound file sizes. RLIMIT_FSIZE also clips .NET's sparse JIT backing file.
ulimit -c 0
mkdir -p /scratch/app "$TMPDIR" "$HOME"
mkdir -p "$NUGET_PACKAGES"
cp -r /feed/verified-cache/. "$NUGET_PACKAGES/"
shopt -s nullglob
seed_archives=("$NUGET_PACKAGES"/*/*/*.nupkg)
(( ${#seed_archives[@]} > 0 ))
for archive in "${seed_archives[@]}"; do
    [[ ${archive##*/} != cadenza.* ]]
    cmp -s "$archive" "/feed/${archive##*/}"
done
shopt -u nullglob
cp /input/*.cs /scratch/app/
cp /input/global.json /scratch/app/
cat > /scratch/app/NuGet.Config <<'XML'
<configuration>
  <packageSources><clear/><add key="offline" value="/feed"/></packageSources>
  <fallbackPackageFolders><clear/></fallbackPackageFolders>
</configuration>
XML
cd /scratch/app
[[ ! -e "$NUGET_PACKAGES/${sdk,,}/$version" ]]
build_failure() {
    tail -c 8192 "$1" >&2
    for stat in memory.events memory.peak pids.events; do
        printf '%s\n' "$stat" >&2
        cat "/sys/fs/cgroup/$stat" >&2
    done
    df -h /scratch /tmp /dev/shm >&2
    ulimit -a >&2
    exit 1
}
dotnet restore app.cs --disable-build-servers --disable-parallel -v:diag \
    -p:NuGetAudit=false >/scratch/restore.log 2>&1 || build_failure /scratch/restore.log
dotnet build app.cs --no-restore --disable-build-servers -v:diag \
    -p:UseSharedCompilation=false -p:BuildInParallel=false >/scratch/build.log 2>&1 || build_failure /scratch/build.log
installed="$NUGET_PACKAGES/${sdk,,}/$version"
props="$installed/Sdk/Sdk.props"
test -f "$props"
grep -Fq "$props" /scratch/build.log
grep -Eq '"source":[[:space:]]*"/feed"' "$installed/.nupkg.metadata"
printf 'candidate_sha256:%s\n' "$(sha256sum "$installed/${sdk,,}.$version.nupkg" | cut -d' ' -f1)"

emit() {
    printf '%s:' "$1"
    base64 -w0 "$2"
    printf '\n'
}

run=(dotnet run --no-build --file app.cs)
case "$mode" in
    console)
        code=0
        "${run[@]}" -- 0 >/scratch/stdout 2>/scratch/stderr || code=$?
        printf '%d' "$code" >/scratch/exit
        emit stdout /scratch/stdout
        emit exit /scratch/exit
        ;;
    worker)
        printf 'stop\n' | "${run[@]}" >/scratch/stdout 2>/scratch/stderr
        emit stdout /scratch/stdout
        ;;
    web|agent)
        "${run[@]}" >/scratch/stdout 2>/scratch/stderr &
        server=$!
        trap 'kill "$server" 2>/dev/null || true; wait "$server" 2>/dev/null || true' EXIT
        address=
        for ((attempt=0; attempt<150; attempt++)); do
            address=$(grep -m1 -Eo 'http://127\.0\.0\.1:[0-9]+' /scratch/stdout || true)
            [[ -z $address ]] || break
            if ! kill -0 "$server" 2>/dev/null; then tail -c 8192 /scratch/stderr >&2; exit 1; fi
            sleep 0.1
        done
        [[ $address =~ ^http://127\.0\.0\.1:[0-9]+$ ]]
        http() {
            local name=$1 path=$2
            shift 2
            curl --noproxy '*' --silent --show-error --max-time 10 --output "/scratch/$name.body" \
                --write-out '%{http_code}' "$@" "$address$path" >"/scratch/$name.status"
            emit "$name.body" "/scratch/$name.body"
            emit "$name.status" "/scratch/$name.status"
        }
        if [[ $mode == web ]]; then
            http web /candidate
        else
            http chat /v1/chat/completions -H 'Content-Type: application/json' \
                -d '{"model":"cadenza-agent","messages":[{"role":"user","content":"ping"}]}'
            http responses /v1/responses -H 'Content-Type: application/json' \
                -d '{"model":"cadenza-agent","input":"ping","store":false}'
        fi
        ;;
    mcp)
        [[ $input =~ ^ping-[0-9a-f]+$ ]]
        coproc APP { "${run[@]}" 2>/scratch/stderr; }
        pid=$APP_PID
        trap 'kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true' EXIT
        exec {tx}>&"${APP[1]}" {rx}<&"${APP[0]}"
        mcp() {
            local id=$1 line
            printf '%s\n' "$2" >&"$tx"
            while IFS= read -r -t 15 -u "$rx" line; do
                printf '%s\n' "$line" >>/scratch/frames
                [[ $line =~ \"id\"[[:space:]]*:[[:space:]]*$id[[:space:]]*[,}] ]] && return 0
            done
            tail -c 8192 /scratch/stderr >&2
            return 1
        }
        mcp 1 '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"candidate-test","version":"1.0"}}}'
        printf '%s\n' '{"jsonrpc":"2.0","method":"notifications/initialized"}' >&"$tx"
        mcp 2 '{"jsonrpc":"2.0","id":2,"method":"tools/list"}'
        mcp 3 "$(printf '{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"echo_candidate","arguments":{"text":"%s"}}}' "$input")"
        emit frames /scratch/frames
        ;;
    *) exit 2 ;;
esac

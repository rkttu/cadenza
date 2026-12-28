from pathlib import Path

from .protocol import DIGEST_IMAGE, Limits


def require_rootless_limits(info: dict) -> None:
    security = info.get("SecurityOptions")
    if (not isinstance(security, list) or "name=rootless" not in security
            or info.get("OSType") != "linux" or info.get("CgroupVersion") != "2"
            or any(info.get(key) is not True for key in ("MemoryLimit", "PidsLimit", "CPUCfsQuota"))):
        raise ValueError("A rootless Docker engine with enforced cgroup v2 limits is required.")


def require_rootless_podman(info: dict) -> None:
    host = info.get("host", {})
    if (host.get("security", {}).get("rootless") is not True or host.get("os") != "linux"
            or host.get("cgroupVersion") != "v2"):
        raise ValueError("The pilot requires rootless Linux Podman with cgroup v2.")


def container_arguments(image: str, inputs: Path, feed: Path, limits: Limits) -> list[str]:
    """Prepare confinement arguments. Offline replay never starts a container."""
    if not DIGEST_IMAGE.fullmatch(image):
        raise ValueError("A digest-pinned image is required.")
    paths = [path.resolve(strict=True) for path in (inputs, feed)]
    if (any(not path.is_dir() or "," in str(path) for path in paths)
            or paths[0].is_relative_to(paths[1]) or paths[1].is_relative_to(paths[0])):
        raise ValueError("Provide separate input and package feed directories.")
    return [
        "--pull", "never", "--network", "none", "--read-only", "--cap-drop", "ALL",
        "--security-opt", "no-new-privileges", "--user", "65532:65532",
        "--cpus", str(limits.cpu), "--memory", f"{limits.memory_mb}m",
        "--memory-swap", f"{limits.memory_mb}m",
        "--pids-limit", str(limits.processes),
        "--shm-size", "64m",
        "--tmpfs", f"/scratch:rw,exec,nosuid,nodev,size={limits.scratch_mb}m,mode=1777",
        "--tmpfs", "/tmp:rw,noexec,nosuid,nodev,size=64m,mode=1777",
        "--mount", f"type=bind,source={paths[0]},target=/input,readonly",
        "--mount", f"type=bind,source={paths[1]},target=/feed,readonly",
        "--workdir", "/scratch", "--env", "DOTNET_CLI_HOME=/scratch/cli",
        "--env", "NUGET_PACKAGES=/scratch/packages", "--env", "TMPDIR=/scratch/tmp",
        "--env", "HOME=/scratch/home", "--env", "DOTNET_CLI_TELEMETRY_OPTOUT=1",
        "--env", "DOTNET_NOLOGO=1", "--env", "DOTNET_CLI_UI_LANGUAGE=en-US",
        # The SDK image defaults to a wildcard HTTP port. The fixtures bind their own loopback ports.
        "--env", "ASPNETCORE_HTTP_PORTS=",
        "--env", "DOTNET_EnableDiagnostics=0", "--env", f"DOTNET_PROCESSOR_COUNT={limits.cpu}",
        image,
    ]

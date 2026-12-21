#!/usr/bin/env bash
set -Eeuo pipefail

has_runtime() {
  local runtimes
  [[ -x $1 ]] && runtimes=$("$1" --list-runtimes) || return 1
  grep -Eq '^Microsoft\.AspNetCore\.App 11\.0\.[0-9]+ ' <<< "$runtimes" &&
    grep -Eq '^Microsoft\.NETCore\.App 11\.0\.[0-9]+ ' <<< "$runtimes"
}

install_runtime() (
  trap 'echo "TailorFolio runtime installation failed at line $LINENO." >&2' ERR
  local base=$1 system=${2:-/usr/bin/dotnet} version=11.0.1 arch sha temp
  local target="$base/aspnetcore-$version"
  if has_runtime "$system"; then
    echo 'Using system ASP.NET Core 11.'
    ln -sfn "$system" "$base/dotnet"
    exit 0
  fi
  if ! has_runtime "$target/dotnet"; then
    # SHA-512 from Microsoft's .NET 11 releases.json, standard ASP.NET Core runtime.
    case $(uname -m) in
      x86_64)
        arch=x64
        sha=dd0209247d4d0502e72a41a4bee8466eb78e0c2684d9fe247c1cb6403d9f6f01fb289169a66d7cb4ac26f0aca0b88b987204278b5bada62066439d5534b851e9 ;;
      aarch64)
        arch=arm64
        sha=6eb30320c2dfeed911f0421bdde6d33b9f6ae1b176f296bde78932316644fb09f3235f8b090910e96f943851a38089ff02beed7fb88f5be0bffaa17341dba54c ;;
      *) echo 'Unsupported architecture for the private runtime.' >&2; exit 1 ;;
    esac
    echo "Installing ASP.NET Core $version for TailorFolio only (linux-$arch)."
    temp=$(mktemp -d "$base/.download-XXXXXXXX")
    trap 'rm -rf "$temp"' EXIT
    curl -q -fsSL --proto '=https' --retry 3 --max-time 120 \
      "https://builds.dotnet.microsoft.com/dotnet/aspnetcore/Runtime/$version/aspnetcore-runtime-$version-linux-$arch.tar.gz" \
      -o "$temp/runtime.tar.gz"
    echo "$sha  $temp/runtime.tar.gz" | sha512sum --check
    install -d -m 755 "$temp/runtime"
    tar -xzf "$temp/runtime.tar.gz" --no-same-owner -C "$temp/runtime"
    has_runtime "$temp/runtime/dotnet"
    mv -T "$temp/runtime" "$target"
  fi
  ln -sfn "$target/dotnet" "$base/dotnet"
)

if [[ ${BASH_SOURCE[0]} == "$0" ]]; then install_runtime "$1"; fi

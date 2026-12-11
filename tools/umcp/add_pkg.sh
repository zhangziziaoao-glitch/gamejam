#!/usr/bin/env bash
# 批量装包：add_package -> 轮询 status 直到 succeeded/failed
# 用法: ./add_pkg.sh com.unity.2d.sprite com.unity.ugui ...
set -u
cd "$(dirname "$0")/../.." || exit 1

for pkg in "$@"; do
  echo "########## $pkg ##########"
  out=$(python tools/umcp/umcp.py call manage_packages "{\"action\":\"add_package\",\"package\":\"$pkg\"}" 2>&1 | head -1)
  echo "$out"
  job=$(printf '%s' "$out" | sed -n 's/.*"job_id":"\([a-f0-9]*\)".*/\1/p')
  if [ -z "$job" ]; then
    echo "!! 拿不到 job_id，跳过 $pkg"
    continue
  fi
  for i in $(seq 1 40); do
    st=$(python tools/umcp/umcp.py call manage_packages "{\"action\":\"status\",\"job_id\":\"$job\"}" 2>&1 | head -1)
    if printf '%s' "$st" | grep -q '"status":"succeeded"'; then
      ver=$(printf '%s' "$st" | sed -n 's/.*"result_version":"\([^"]*\)".*/\1/p')
      echo "OK  $pkg  version=$ver"
      break
    fi
    if printf '%s' "$st" | grep -q '"status":"failed"'; then
      echo "FAIL $pkg"
      echo "$st"
      break
    fi
    sleep 5
  done
done
echo "=== done ==="

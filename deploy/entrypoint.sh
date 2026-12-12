#!/bin/sh
# Runs Kestrel and nginx side by side under tini.
# - SIGTERM: stop nginx first (no new requests), then Kestrel, and wait for
#   Kestrel so its shutdown flush saves every board.
# - If either process exits on its own, stop the other and exit non-zero so
#   Docker or Kubernetes restarts the container.
set -u

cd /app

./ExCollab &
api_pid=$!

nginx -c /app/nginx.conf -e stderr -g 'daemon off;' &
nginx_pid=$!

stop_all() {
    kill -QUIT "$nginx_pid" 2>/dev/null
    wait "$nginx_pid" 2>/dev/null

    kill -TERM "$api_pid" 2>/dev/null
    wait "$api_pid" 2>/dev/null
}

on_signal() {
    stop_all
    exit 0
}

trap on_signal TERM INT

while kill -0 "$api_pid" 2>/dev/null && kill -0 "$nginx_pid" 2>/dev/null; do
    # a short sleep that a signal can interrupt
    sleep 1 &
    wait $!
done

echo "entrypoint: a process exited unexpectedly, stopping the container" >&2

stop_all

exit 1

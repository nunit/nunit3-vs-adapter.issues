# Sourced by .github/workflows/issue1587-cancel.yml on Linux, from the folder to test.
# GitHub sends SIGINT on cancel to the step's top-level process only: this bash.
case "$LAUNCH" in
  exec)
    # dotnet test replaces bash, so it gets the SIGINT itself
    exec dotnet test --no-build
    ;;
  group)
    # Start dotnet test in its own process group, and pass SIGINT/SIGTERM on to the whole group,
    # the test app included, the same way a terminal does for Ctrl+C
    set -m
    dotnet test --no-build &
    pid=$!
    trap 'echo "bash: passing $(date -u +%T) signal on to group $pid"; kill -INT -- -$pid' INT TERM
    wait $pid
    wait $pid
    ;;
  *)
    dotnet test --no-build
    ;;
esac

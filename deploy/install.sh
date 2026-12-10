#!/usr/bin/env bash
# =============================================================================
#  Pinventory – installer and updater for Debian / Ubuntu
#  (LXC container, VM or bare metal, amd64 and arm64)
#
#  Install:   bash -c "$(curl -fsSL https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/install.sh)"
#  Update:    update            (stable release)
#             update --dev      (current development build)
#  Other:     pinventory status | logs | uninstall [--purge] | version
#
#  https://github.com/cuban8IO/pinventory · MIT License
# =============================================================================
set -Eeuo pipefail

# Neutral locale for all tools (avoids "Setting locale failed" when the caller's LANG is not installed).
export LANG=C.UTF-8 LC_ALL=C.UTF-8 LANGUAGE=
export DEBIAN_FRONTEND=noninteractive APT_LISTCHANGES_FRONTEND=none NEEDRESTART_MODE=a

REPO="cuban8IO/pinventory"
APP_DIR="/opt/pinventory"
DATA_DIR="/var/lib/pinventory"
CONF_DIR="/etc/pinventory"
ENV_FILE="${CONF_DIR}/pinventory.env"
CHANNEL_FILE="${CONF_DIR}/channel"
LOG="/var/log/pinventory-install.log"
SERVICE="pinventory"
SERVICE_USER="pinventory"
SELF="/usr/local/bin/pinventory"
DEFAULT_PORT=5285

# Called from the Proxmox script: print machine-readable progress, the host renders it.
EMBEDDED=${PINVENTORY_EMBEDDED:-}

# ---- look & feel -------------------------------------------------------------
if [[ -t 1 && -z $EMBEDDED ]]; then
  BL=$'\e[36m'; GN=$'\e[1;92m'; RD=$'\e[01;31m'; YW=$'\e[33m'; DIM=$'\e[2m'; BOLD=$'\e[1m'; CL=$'\e[0m'
else
  BL=""; GN=""; RD=""; YW=""; DIM=""; BOLD=""; CL=""
fi
CM="${GN}✔${CL}"; CROSS="${RD}✖${CL}"; INFO="${YW}➜${CL}"
SPINNER_PID=""
PKG_DIR=""

header() {
  [[ -n $EMBEDDED ]] && return
  clear 2>/dev/null || true
  cat <<EOF
${BL}
    ____  _                       __
   / __ \(_)___ _   _____  ____  / /_____  _______  __
  / /_/ / / __ \ | / / _ \/ __ \/ __/ __ \/ ___/ / / /
 / ____/ / / / / |/ /  __/ / / / /_/ /_/ / /  / /_/ /
/_/   /_/_/ /_/|___/\___/_/ /_/\__/\____/_/   \__, /
                                             /____/
${CL}${BOLD}   Inventory management for electronic components${CL}

EOF
}

spinner() {
  local frames=(⠋ ⠙ ⠹ ⠸ ⠼ ⠴ ⠦ ⠧ ⠇ ⠏) i=0
  printf '\e[?25l'
  while true; do printf "\r ${YW}%s${CL} %s" "${frames[i++ % ${#frames[@]}]}" "$1"; sleep 0.1; done
}
stop_spinner() {
  if [[ -n $SPINNER_PID ]]; then
    kill "$SPINNER_PID" 2>/dev/null || true
    wait "$SPINNER_PID" 2>/dev/null || true
    SPINNER_PID=""
    printf '\r\e[K\e[?25h'
  fi
}
msg_info() {
  stop_spinner
  if [[ -n $EMBEDDED ]]; then echo "@@INFO $1"
  elif [[ -t 1 ]]; then spinner "$1" & SPINNER_PID=$!
  else echo " - $1"; fi
}
msg_ok() { stop_spinner; if [[ -n $EMBEDDED ]]; then echo "@@OK $1"; else echo -e " ${CM} ${GN}$1${CL}"; fi; }
msg_warn() { stop_spinner; if [[ -n $EMBEDDED ]]; then echo "@@WARN $1"; else echo -e " ${INFO} ${YW}$1${CL}"; fi; }
msg_error() { stop_spinner; if [[ -n $EMBEDDED ]]; then echo "@@ERROR $1"; else echo -e " ${CROSS} ${RD}$1${CL}"; fi; }
msg_log() { if [[ -n $EMBEDDED ]]; then echo "@@LOG $1"; else echo -e "   ${DIM}$1${CL}"; fi; }
die() { msg_error "$1"; exit 1; }
on_error() {
  local line=$1 command=$2
  stop_spinner
  msg_error "Failed in line ${line}: ${command}"
  if [[ -s $LOG ]]; then
    msg_log "Last lines of ${LOG}:"
    tail -n 12 "$LOG" | while IFS= read -r l; do msg_log "$l"; done
  fi
}
trap 'on_error $LINENO "$BASH_COMMAND"' ERR
trap stop_spinner EXIT

# Runs a command quietly; its output goes to the install log.
quiet() { "$@" >>"$LOG" 2>&1; }

# ---- helpers -------------------------------------------------------------------
need_root() { [[ $EUID -eq 0 ]] || die "Please run as root (e.g. with sudo)."; }

detect_arch() {
  case "$(uname -m)" in
    x86_64 | amd64) echo "x64" ;;
    aarch64 | arm64) echo "arm64" ;;
    *) die "Unsupported architecture: $(uname -m) (supported: x86_64, aarch64)" ;;
  esac
}

# Where the files of a channel's release live (packages, SHA256SUMS and, from 1.1.1 on, install.sh).
release_base() {
  if [[ $1 == dev ]]; then
    echo "https://github.com/${REPO}/releases/download/dev"
  else
    echo "https://github.com/${REPO}/releases/latest/download"
  fi
}

installed_version() { [[ -f "${APP_DIR}/VERSION" ]] && cat "${APP_DIR}/VERSION" || echo "none"; }

current_port() {
  local url
  url=$(grep -oP '^ASPNETCORE_URLS=\K.*' "$ENV_FILE" 2>/dev/null || true)
  [[ $url =~ :([0-9]+) ]] && echo "${BASH_REMATCH[1]}" || echo "$DEFAULT_PORT"
}

primary_ip() { hostname -I 2>/dev/null | awk '{print $1}'; }

install_dependencies() {
  msg_info "Installing dependencies"
  quiet apt-get update
  # ICU is needed for number and date formats; the package name differs per release (libicu72, libicu74, libicu76 …).
  local icu
  icu=$(apt-cache search --names-only '^libicu[0-9]+$' 2>/dev/null | awk '{print $1}' | sort -V | tail -n1)
  quiet apt-get install -y -o Dpkg::Options::=--force-confdef -o Dpkg::Options::=--force-confold \
    curl ca-certificates tar gzip sqlite3 ${icu:+$icu}
  msg_ok "Installed dependencies${icu:+ ($icu)}"
}

download_package() {
  # Downloads the package into $PKG_DIR (a global, so progress messages can stay on stdout).
  local channel=$1 arch target base file
  arch=$(detect_arch)
  target=$(mktemp -d)
  base=$(release_base "$channel")
  file="pinventory-linux-${arch}.tar.gz"
  msg_info "Downloading Pinventory (${channel}, linux-${arch})"
  curl -fsSL --retry 3 "${base}/${file}" -o "${target}/${file}" \
    || die "Download failed – is there a ${channel} release for linux-${arch} yet?"
  curl -fsSL --retry 3 "${base}/SHA256SUMS" -o "${target}/SHA256SUMS" \
    || die "Could not download the checksums (SHA256SUMS) of the ${channel} release."
  # Only install what the release lists: a broken or swapped download stops here, before anything changes.
  grep -E "^[0-9a-f]{64} [ *]${file}\$" "${target}/SHA256SUMS" >"${target}/expected" \
    || die "The ${channel} release has no checksum for ${file}."
  (cd "$target" && sha256sum --check --status expected) \
    || die "Checksum mismatch for ${file} – the download is damaged or not the published file. Nothing was changed; try again later."
  mkdir -p "${target}/app"
  tar -xzf "${target}/${file}" -C "${target}/app" --no-same-owner
  msg_ok "Downloaded Pinventory $(cat "${target}/app/VERSION" 2>/dev/null || echo "?")"
  PKG_DIR=$target
}

# Copies the downloaded files to $APP_DIR with permissions the service user can use
# (packages up to 1.0.0 contain the build folder with mode 0700).
install_files() {
  mkdir -p "$APP_DIR"
  cp -r "${PKG_DIR}/app/." "$APP_DIR/"
  rm -rf "$PKG_DIR"
  chown -R root:root "$APP_DIR"
  chmod -R u=rwX,go=rX "$APP_DIR"
  chmod 755 "$APP_DIR" "${APP_DIR}/Pinventory"
}

write_service() {
  local port=$1
  mkdir -p "$CONF_DIR"
  if [[ ! -f $ENV_FILE ]]; then
    cat >"$ENV_FILE" <<EOF
# Pinventory configuration – restart after changes: systemctl restart ${SERVICE}
ASPNETCORE_URLS=http://0.0.0.0:${port}
ASPNETCORE_ENVIRONMENT=Production
Pinventory__DataDirectory=${DATA_DIR}
PINVENTORY_DEPLOYMENT=lxc
DOTNET_CLI_TELEMETRY_OPTOUT=1
# Mouser__ApiKey=your-key   (or enter it under Settings → Mouser)
# Pinventory__StarterDataLanguage=de   (German starter data for a new database)
EOF
  fi
  chmod 755 "$CONF_DIR"
  chmod 640 "$ENV_FILE"
  chown root:"$SERVICE_USER" "$ENV_FILE"
  # No systemd sandboxing (ProtectSystem …): it needs mount namespaces, which unprivileged containers often lack.
  cat >/etc/systemd/system/${SERVICE}.service <<EOF
[Unit]
Description=Pinventory – inventory management for electronic components
Documentation=https://github.com/${REPO}
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=${SERVICE_USER}
Group=${SERVICE_USER}
WorkingDirectory=${APP_DIR}
EnvironmentFile=${ENV_FILE}
ExecStart=${APP_DIR}/Pinventory
Restart=always
RestartSec=3
NoNewPrivileges=true

[Install]
WantedBy=multi-user.target
EOF
  systemctl daemon-reload
}

install_self() {
  # Keep exactly the script that is running as "pinventory" (no second download) …
  if [[ -f "${BASH_SOURCE[0]:-}" && "${BASH_SOURCE[0]}" != "$SELF" ]]; then
    install -m 755 "${BASH_SOURCE[0]}" "$SELF"
  elif [[ -n ${BASH_EXECUTION_STRING:-} ]]; then
    # started as bash -c "$(curl …)" (one-line install, update wrappers up to 1.1.0)
    printf '%s\n' "$BASH_EXECUTION_STRING" >"${SELF}.new" && install -m 755 "${SELF}.new" "$SELF"
    rm -f "${SELF}.new"
  fi
  # … and offer the usual "update" command. It runs the installer of the release it updates to,
  # so fixes in the installer reach existing installations – but only if the file matches the
  # release's SHA256SUMS. Otherwise (offline, release without installer) the installed copy runs.
  {
    echo '#!/usr/bin/env bash'
    echo '# Updates Pinventory – "update --dev" switches to the development build, "update --stable" back.'
    printf 'REPO=%q CHANNEL_FILE=%q SELF=%q\n' "$REPO" "$CHANNEL_FILE" "$SELF"
    cat <<'EOF'
channel=$(cat "$CHANNEL_FILE" 2>/dev/null || echo stable)
for arg in "$@"; do
  case $arg in --dev) channel=dev ;; --stable) channel=stable ;; esac
done
if [[ $channel == dev ]]; then
  base="https://github.com/${REPO}/releases/download/dev"
else
  base="https://github.com/${REPO}/releases/latest/download"
fi
dir=$(mktemp -d)
trap 'rm -rf "$dir"' EXIT
if curl -fsSL --max-time 20 "${base}/install.sh" -o "${dir}/install.sh" 2>/dev/null \
  && curl -fsSL --max-time 20 "${base}/SHA256SUMS" -o "${dir}/SHA256SUMS" 2>/dev/null; then
  if grep -E '^[0-9a-f]{64} [ *]install\.sh$' "${dir}/SHA256SUMS" >"${dir}/expected" \
    && (cd "$dir" && sha256sum --check --status expected); then
    bash "${dir}/install.sh" update "$@"
    exit $?
  fi
  echo "Warning: the installer of the ${channel} release does not match its SHA256SUMS – using the installed copy instead." >&2
fi
rm -rf "$dir"
exec "$SELF" update "$@"
EOF
  } >/usr/bin/update
  chmod 755 /usr/bin/update
}

wait_until_up() {
  local port=$1
  for _ in $(seq 1 60); do
    curl -fsS -o /dev/null "http://127.0.0.1:${port}/" 2>/dev/null && return 0
    sleep 1
  done
  return 1
}

show_service_log() {
  msg_log "Last lines of the service log (journalctl -u ${SERVICE}):"
  journalctl -u "$SERVICE" -n 15 --no-pager -o cat 2>/dev/null | while IFS= read -r l; do msg_log "$l"; done
}

backup_data() {
  [[ -f "${DATA_DIR}/pinventory.db" ]] || return 0
  local dir="${DATA_DIR}/backups" stamp
  stamp=$(date +%Y%m%d-%H%M%S)
  mkdir -p "$dir"
  if command -v sqlite3 >/dev/null; then
    sqlite3 "${DATA_DIR}/pinventory.db" ".backup '${dir}/pinventory-${stamp}.db'"
  else
    cp "${DATA_DIR}/pinventory.db" "${dir}/pinventory-${stamp}.db"
  fi
  chown -R "$SERVICE_USER":"$SERVICE_USER" "$dir"
  # keep the last 10 backups
  ls -1t "${dir}"/pinventory-*.db 2>/dev/null | tail -n +11 | xargs -r rm -f
  msg_ok "Backed up the database (${dir}/pinventory-${stamp}.db)"
}

summary() {
  [[ -n $EMBEDDED ]] && return
  local port ip
  port=$(current_port)
  ip=$(primary_ip)
  echo
  echo -e "  ${GN}Pinventory $(installed_version) is running.${CL}"
  echo
  echo -e "  ${BOLD}Open${CL}      ${BL}http://${ip:-<ip>}:${port}${CL}"
  echo -e "  ${BOLD}Update${CL}    ${BL}update${CL}   ${DIM}(development build: update --dev)${CL}"
  echo -e "  ${BOLD}Data${CL}      ${DATA_DIR}"
  echo -e "  ${BOLD}Config${CL}    ${ENV_FILE}"
  echo -e "  ${BOLD}Logs${CL}      ${BL}pinventory logs${CL}"
  if [[ -s "${DATA_DIR}/setup-code.txt" ]]; then
    echo
    echo -e "  ${BOLD}Setup code${CL} ${GN}$(cat "${DATA_DIR}/setup-code.txt")${CL}   ${DIM}(needed to create the first account)${CL}"
  fi
  echo
}

# ---- commands ------------------------------------------------------------------
cmd_install() {
  local channel=$1 port=$2
  need_root
  header
  if [[ -x "${APP_DIR}/Pinventory" ]]; then
    msg_warn "Pinventory is already installed – running an update instead."
    cmd_update "$channel" ""
    return
  fi
  command -v apt-get >/dev/null || die "This installer supports Debian and Ubuntu (apt)."
  command -v systemctl >/dev/null || die "systemd is required."
  : >"$LOG"
  install_dependencies

  msg_info "Creating user and folders"
  id -u "$SERVICE_USER" >/dev/null 2>&1 || useradd --system --home-dir "$DATA_DIR" --shell /usr/sbin/nologin "$SERVICE_USER"
  mkdir -p "$DATA_DIR" "$CONF_DIR"
  chown -R "$SERVICE_USER":"$SERVICE_USER" "$DATA_DIR"
  chmod 750 "$DATA_DIR"
  echo "$channel" >"$CHANNEL_FILE"
  msg_ok "Created user '${SERVICE_USER}' and ${DATA_DIR}"

  download_package "$channel"
  msg_info "Installing to ${APP_DIR}"
  install_files
  msg_ok "Installed to ${APP_DIR}"

  msg_info "Setting up the service"
  write_service "$port"
  install_self
  systemctl enable -q --now "$SERVICE"
  msg_ok "Set up and started the service '${SERVICE}'"

  msg_info "Waiting for Pinventory to start"
  if ! wait_until_up "$port"; then
    msg_error "Pinventory did not start"
    show_service_log
    exit 1
  fi
  msg_ok "Pinventory $(installed_version) is up on port ${port}"
  summary
}

cmd_update() {
  local channel=$1 force=$2 old new port
  need_root
  [[ -d $APP_DIR ]] || die "Pinventory is not installed yet – run the installer first."
  header
  [[ -n $channel ]] || channel=$(cat "$CHANNEL_FILE" 2>/dev/null || echo stable)
  mkdir -p "$CONF_DIR"
  echo "$channel" >"$CHANNEL_FILE"
  touch "$LOG"
  old=$(installed_version)
  port=$(current_port)
  msg_log "Installed: ${old} · channel: ${channel}"

  download_package "$channel"
  new=$(cat "${PKG_DIR}/app/VERSION" 2>/dev/null || echo "?")
  if [[ $new == "$old" && $force != force ]] && systemctl is-active -q "$SERVICE" && wait_until_up "$port"; then
    rm -rf "$PKG_DIR"
    install_self
    msg_ok "Already up to date (${old})"
    return 0
  fi

  msg_info "Stopping Pinventory"
  systemctl stop "$SERVICE" || true
  msg_ok "Stopped Pinventory"
  backup_data

  msg_info "Installing ${new}"
  rm -rf "${APP_DIR}.old"
  mv "$APP_DIR" "${APP_DIR}.old"
  install_files
  write_service "$port"
  msg_ok "Installed ${new} (was ${old})"

  msg_info "Starting Pinventory"
  systemctl start "$SERVICE"
  if wait_until_up "$port"; then
    rm -rf "${APP_DIR}.old"
    msg_ok "Pinventory ${new} is up on port ${port}"
  else
    msg_error "The new version did not start – rolling back to ${old}"
    show_service_log
    systemctl stop "$SERVICE" || true
    rm -rf "$APP_DIR"
    mv "${APP_DIR}.old" "$APP_DIR"
    systemctl start "$SERVICE" || true
    die "Rolled back. Database backups are in ${DATA_DIR}/backups."
  fi
  install_self
  summary
}

# Emergency: new random password (and optionally no 2FA) for a user – runs the app once as the service user.
cmd_reset_password() {
  local user=$1 disable2fa=$2
  need_root
  [[ -n $user ]] || die "Usage: pinventory reset-password <username> [--disable-2fa]"
  [[ -x "${APP_DIR}/Pinventory" ]] || die "Pinventory is not installed."
  local envs=()
  while IFS= read -r line; do [[ -n $line && $line != "#"* ]] && envs+=("$line"); done <"$ENV_FILE"
  cd "$APP_DIR"
  runuser -u "$SERVICE_USER" -- env "${envs[@]}" Logging__LogLevel__Default=Warning \
    "${APP_DIR}/Pinventory" reset-password "$user" ${disable2fa:+--disable-2fa}
}

# Setup code for the first account – exists only until that account has been created.
cmd_setup_code() {
  need_root
  if [[ -s "${DATA_DIR}/setup-code.txt" ]]; then
    cat "${DATA_DIR}/setup-code.txt"
  else
    die "No setup code – the first account already exists (or Pinventory has not started yet)."
  fi
}

cmd_uninstall() {
  local purge=$1
  need_root
  header
  msg_info "Removing Pinventory"
  systemctl disable -q --now "$SERVICE" 2>/dev/null || true
  rm -f /etc/systemd/system/${SERVICE}.service /usr/bin/update
  systemctl daemon-reload
  rm -rf "$APP_DIR" "${APP_DIR}.old"
  msg_ok "Removed the app and the service"
  if [[ $purge == purge ]]; then
    rm -rf "$DATA_DIR" "$CONF_DIR" "$LOG"
    userdel "$SERVICE_USER" 2>/dev/null || true
    msg_ok "Removed data, configuration and user"
  else
    msg_warn "Kept your data in ${DATA_DIR} and the configuration in ${CONF_DIR} (use --purge to delete them)"
  fi
  rm -f "$SELF"
}

usage() {
  cat <<EOF
Usage: pinventory <command> [options]

Commands:
  install [--dev] [--port N]   Install Pinventory (default port ${DEFAULT_PORT})
  update  [--dev|--stable] [--force]
                               Update to the latest stable release or development build
  status                       Show service status
  logs                         Follow the log
  version                      Show the installed version
  reset-password <user> [--disable-2fa]
                               Set a new random password (e.g. when locked out)
  setup-code                   Show the code needed to create the first account
  uninstall [--purge]          Remove Pinventory (--purge also deletes all data)
EOF
}

main() {
  local command=${1:-install}
  [[ $# -gt 0 ]] && shift
  local channel="" port=$DEFAULT_PORT force="" purge="" target_user="" disable2fa=""
  if [[ $command == reset-password && $# -gt 0 && $1 != --* ]]; then target_user=$1; shift; fi
  while [[ $# -gt 0 ]]; do
    case $1 in
      --dev) channel=dev ;;
      --stable) channel=stable ;;
      --port) port=${2:?--port needs a value}; shift ;;
      --force) force=force ;;
      --purge) purge=purge ;;
      --disable-2fa) disable2fa=yes ;;
      -h | --help) usage; exit 0 ;;
      *) usage; die "Unknown option: $1" ;;
    esac
    shift
  done
  [[ $port =~ ^[0-9]+$ ]] || die "Invalid port: $port"

  case $command in
    install) cmd_install "${channel:-stable}" "$port" ;;
    update) cmd_update "$channel" "$force" ;;
    status) systemctl status "$SERVICE" --no-pager ;;
    logs) journalctl -u "$SERVICE" -f ;;
    version) installed_version ;;
    uninstall) cmd_uninstall "$purge" ;;
    reset-password) cmd_reset_password "$target_user" "$disable2fa" ;;
    setup-code) cmd_setup_code ;;
    help | -h | --help) usage ;;
    *) usage; die "Unknown command: $command" ;;
  esac
}

main "$@"

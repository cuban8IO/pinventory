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

REPO="cuban8IO/pinventory"
RAW="https://raw.githubusercontent.com/${REPO}/main"
APP_DIR="/opt/pinventory"
DATA_DIR="/var/lib/pinventory"
CONF_DIR="/etc/pinventory"
ENV_FILE="${CONF_DIR}/pinventory.env"
CHANNEL_FILE="${CONF_DIR}/channel"
SERVICE="pinventory"
SERVICE_USER="pinventory"
SELF="/usr/local/bin/pinventory"
DEFAULT_PORT=5285

# ---- look & feel -------------------------------------------------------------
if [[ -t 1 ]]; then
  BL=$'\e[36m'; GN=$'\e[1;92m'; RD=$'\e[01;31m'; YW=$'\e[33m'; DGN=$'\e[32m'; BOLD=$'\e[1m'; CL=$'\e[0m'
else
  BL=""; GN=""; RD=""; YW=""; DGN=""; BOLD=""; CL=""
fi
CM="${GN}✔${CL}"; CROSS="${RD}✖${CL}"; INFO="${YW}➜${CL}"
SPINNER_PID=""
PKG_DIR=""

header() {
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
  echo
}

spinner() {
  local frames='⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏' i=0
  while true; do printf "\r ${YW}%s${CL} %s" "${frames:i++%${#frames}:1}" "$1"; sleep 0.1; done
}
msg_info() {
  [[ -t 1 ]] || { echo " - $1"; return; }
  spinner "$1" & SPINNER_PID=$!
  disown 2>/dev/null || true
}
stop_spinner() {
  if [[ -n "$SPINNER_PID" ]]; then kill "$SPINNER_PID" 2>/dev/null || true; SPINNER_PID=""; printf "\r\e[K"; fi
}
msg_ok() { stop_spinner; echo -e " ${CM} ${GN}$1${CL}"; }
msg_warn() { stop_spinner; echo -e " ${INFO} ${YW}$1${CL}"; }
msg_error() { stop_spinner; echo -e " ${CROSS} ${RD}$1${CL}"; }
die() { msg_error "$1"; exit 1; }
trap 'stop_spinner; msg_error "Failed in line $LINENO: $BASH_COMMAND"' ERR
trap stop_spinner EXIT

# ---- helpers -------------------------------------------------------------------
need_root() { [[ $EUID -eq 0 ]] || die "Please run as root (e.g. with sudo)."; }

detect_arch() {
  case "$(uname -m)" in
    x86_64 | amd64) echo "x64" ;;
    aarch64 | arm64) echo "arm64" ;;
    *) die "Unsupported architecture: $(uname -m) (supported: x86_64, aarch64)" ;;
  esac
}

package_url() {
  local channel=$1 arch=$2
  if [[ $channel == dev ]]; then
    echo "https://github.com/${REPO}/releases/download/dev/pinventory-linux-${arch}.tar.gz"
  else
    echo "https://github.com/${REPO}/releases/latest/download/pinventory-linux-${arch}.tar.gz"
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
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -qq >/dev/null
  # ICU is needed for number and date formats; the package name differs per release (libicu72, libicu74, libicu76 …).
  local icu
  icu=$(apt-cache search --names-only '^libicu[0-9]+$' 2>/dev/null | awk '{print $1}' | sort -V | tail -n1)
  apt-get install -y -qq curl ca-certificates tar gzip sqlite3 ${icu:+$icu} >/dev/null
  msg_ok "Installed dependencies${icu:+ ($icu)}"
}

download_package() {
  # Downloads the package into $PKG_DIR (a global, so progress messages can stay on stdout).
  local channel=$1 arch target
  arch=$(detect_arch)
  target=$(mktemp -d)
  msg_info "Downloading Pinventory (${channel}, linux-${arch})"
  curl -fsSL --retry 3 "$(package_url "$channel" "$arch")" -o "${target}/pinventory.tar.gz" \
    || die "Download failed – is there a ${channel} release for linux-${arch} yet?"
  mkdir -p "${target}/app"
  tar -xzf "${target}/pinventory.tar.gz" -C "${target}/app"
  [[ -x "${target}/app/Pinventory" ]] || chmod +x "${target}/app/Pinventory"
  msg_ok "Downloaded Pinventory $(cat "${target}/app/VERSION" 2>/dev/null || echo "?")"
  PKG_DIR=$target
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
    chmod 640 "$ENV_FILE"
    chown root:"$SERVICE_USER" "$ENV_FILE"
  fi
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
# The app restarts itself after HTTPS changes – systemd starts it again.
SuccessExitStatus=0 143
NoNewPrivileges=true
ProtectSystem=full
ReadWritePaths=${DATA_DIR}

[Install]
WantedBy=multi-user.target
EOF
  systemctl daemon-reload
}

install_self() {
  # Keep this script as "pinventory" and offer the usual "update" command.
  if [[ -f "${BASH_SOURCE[0]:-}" && "${BASH_SOURCE[0]}" != "$SELF" ]]; then
    install -m 755 "${BASH_SOURCE[0]}" "$SELF"
  else
    curl -fsSL "${RAW}/deploy/install.sh" -o "${SELF}.new" && install -m 755 "${SELF}.new" "$SELF" && rm -f "${SELF}.new"
  fi
  cat >/usr/bin/update <<EOF
#!/usr/bin/env bash
# Updates Pinventory – "update --dev" switches to the development build, "update --stable" back.
exec ${SELF} update "\$@"
EOF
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
  msg_ok "Backed up the database to ${dir}/pinventory-${stamp}.db"
}

summary() {
  local port ip
  port=$(current_port)
  ip=$(primary_ip)
  echo
  echo -e "${GN}  Pinventory $(installed_version) is running.${CL}"
  echo -e "  ${BOLD}Open:${CL}     ${BL}http://${ip:-<ip>}:${port}${CL}"
  echo -e "  ${BOLD}Update:${CL}   ${BL}update${CL}  (development build: ${BL}update --dev${CL})"
  echo -e "  ${BOLD}Data:${CL}     ${DATA_DIR}"
  echo -e "  ${BOLD}Config:${CL}   ${ENV_FILE}"
  echo -e "  ${BOLD}Logs:${CL}     ${BL}pinventory logs${CL}"
  echo
}

# ---- commands ------------------------------------------------------------------
cmd_install() {
  local channel=$1 port=$2 pkg
  need_root
  header
  [[ -d $APP_DIR ]] && { msg_warn "Pinventory is already installed – running an update instead."; cmd_update "$channel" "" ; return; }
  command -v apt-get >/dev/null || die "This installer supports Debian and Ubuntu (apt)."
  command -v systemctl >/dev/null || die "systemd is required."
  install_dependencies

  msg_info "Creating user and folders"
  id -u "$SERVICE_USER" >/dev/null 2>&1 || useradd --system --home-dir "$DATA_DIR" --shell /usr/sbin/nologin "$SERVICE_USER"
  mkdir -p "$DATA_DIR" "$CONF_DIR"
  chown -R "$SERVICE_USER":"$SERVICE_USER" "$DATA_DIR"
  echo "$channel" >"$CHANNEL_FILE"
  msg_ok "Created user '${SERVICE_USER}' and ${DATA_DIR}"

  download_package "$channel"
  pkg=$PKG_DIR
  msg_info "Installing to ${APP_DIR}"
  mkdir -p "$APP_DIR"
  cp -a "${pkg}/app/." "$APP_DIR/"
  rm -rf "$pkg"
  msg_ok "Installed to ${APP_DIR}"

  msg_info "Setting up the service"
  write_service "$port"
  install_self
  systemctl enable -q --now "$SERVICE"
  msg_ok "Started service '${SERVICE}'"

  msg_info "Waiting for Pinventory to start"
  wait_until_up "$port" || die "Pinventory did not start – see: journalctl -u ${SERVICE} -n 50"
  msg_ok "Pinventory is up"
  summary
}

cmd_update() {
  local channel=$1 force=$2 pkg old new port
  need_root
  [[ -d $APP_DIR ]] || die "Pinventory is not installed yet – run the installer first."
  header
  if [[ -z $channel ]]; then channel=$(cat "$CHANNEL_FILE" 2>/dev/null || echo stable); fi
  echo "$channel" >"$CHANNEL_FILE"
  old=$(installed_version)
  port=$(current_port)
  echo -e " ${INFO} Installed: ${BOLD}${old}${CL} · channel: ${BOLD}${channel}${CL}"

  download_package "$channel"
  pkg=$PKG_DIR
  new=$(cat "${pkg}/app/VERSION" 2>/dev/null || echo "?")
  if [[ $new == "$old" && $force != force ]]; then
    rm -rf "$pkg"
    msg_ok "Already up to date (${old})"
    install_self
    return 0
  fi

  msg_info "Stopping Pinventory"
  systemctl stop "$SERVICE"
  msg_ok "Stopped Pinventory"
  backup_data

  msg_info "Updating ${old} → ${new}"
  rm -rf "${APP_DIR}.old"
  mv "$APP_DIR" "${APP_DIR}.old"
  mkdir -p "$APP_DIR"
  cp -a "${pkg}/app/." "$APP_DIR/"
  rm -rf "$pkg"
  write_service "$port"
  msg_ok "Updated files"

  msg_info "Starting Pinventory"
  systemctl start "$SERVICE"
  if wait_until_up "$port"; then
    rm -rf "${APP_DIR}.old"
    msg_ok "Pinventory ${new} is up"
  else
    msg_error "The new version did not start – rolling back to ${old}"
    systemctl stop "$SERVICE" || true
    rm -rf "$APP_DIR"
    mv "${APP_DIR}.old" "$APP_DIR"
    systemctl start "$SERVICE"
    die "Rolled back. Database backups are in ${DATA_DIR}/backups. Logs: journalctl -u ${SERVICE} -n 50"
  fi
  install_self
  summary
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
    rm -rf "$DATA_DIR" "$CONF_DIR"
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
  uninstall [--purge]          Remove Pinventory (--purge also deletes all data)
EOF
}

main() {
  local command=${1:-install}
  [[ $# -gt 0 ]] && shift
  local channel="" port=$DEFAULT_PORT force="" purge=""
  while [[ $# -gt 0 ]]; do
    case $1 in
      --dev) channel=dev ;;
      --stable) channel=stable ;;
      --port) port=${2:?--port needs a value}; shift ;;
      --force) force=force ;;
      --purge) purge=purge ;;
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
    help | -h | --help) usage ;;
    *) usage; die "Unknown command: $command" ;;
  esac
}

main "$@"

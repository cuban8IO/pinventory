#!/usr/bin/env bash
# =============================================================================
#  Pinventory – LXC container for Proxmox VE
#
#  Run on the Proxmox host (shell as root):
#    bash -c "$(curl -fsSL https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/proxmox/pinventory.sh)"
#
#  Creates a Debian container, installs Pinventory as a service and sets up the
#  "update" command inside the container (update / update --dev).
#
#  https://github.com/cuban8IO/pinventory · MIT License
# =============================================================================
set -Eeuo pipefail

APP="Pinventory"
REPO="cuban8IO/pinventory"
RAW="https://raw.githubusercontent.com/${REPO}/main"

# Defaults (can be changed in the advanced settings)
CT_ID=""
CT_HOSTNAME="pinventory"
CT_DISK=4
CT_CORES=1
CT_RAM=1024
CT_SWAP=512
CT_BRIDGE="vmbr0"
CT_NET="dhcp"
CT_GATEWAY=""
CT_VLAN=""
CT_UNPRIVILEGED=1
CT_STORAGE=""
TEMPLATE_STORAGE=""
APP_PORT=5285
CHANNEL="stable"
ROOT_PASSWORD=""

# ---- look & feel ---------------------------------------------------------------
BL=$'\e[36m'; GN=$'\e[1;92m'; RD=$'\e[01;31m'; YW=$'\e[33m'; BGN=$'\e[4;92m'; BOLD=$'\e[1m'; CL=$'\e[0m'
CM="${GN}✔${CL}"; CROSS="${RD}✖${CL}"; INFO="${YW}➜${CL}"
SPINNER_PID=""
BACKTITLE="Proxmox VE · ${APP} LXC"

header() {
  clear
  cat <<EOF
${BL}
    ____  _                       __
   / __ \(_)___ _   _____  ____  / /_____  _______  __
  / /_/ / / __ \ | / / _ \/ __ \/ __/ __ \/ ___/ / / /
 / ____/ / / / / |/ /  __/ / / / /_/ /_/ / /  / /_/ /
/_/   /_/_/ /_/|___/\___/_/ /_/\__/\____/_/   \__, /
                                             /____/
${CL}${BOLD}   Inventory management for electronic components · Proxmox LXC${CL}
EOF
  echo
}

spinner() {
  local frames=(⠋ ⠙ ⠹ ⠸ ⠼ ⠴ ⠦ ⠧ ⠇ ⠏) i=0
  printf '\e[?25l'
  while true; do printf "\r ${YW}%s${CL} %s" "${frames[i++ % ${#frames[@]}]}" "$1"; sleep 0.1; done
}
msg_info() { stop_spinner; spinner "$1" & SPINNER_PID=$!; }
stop_spinner() {
  if [[ -n "$SPINNER_PID" ]]; then
    kill "$SPINNER_PID" 2>/dev/null || true
    wait "$SPINNER_PID" 2>/dev/null || true
    SPINNER_PID=""
    printf '\r\e[K\e[?25h'
  fi
}
msg_ok() { stop_spinner; echo -e " ${CM} ${GN}$1${CL}"; }
msg_warn() { stop_spinner; echo -e " ${INFO} ${YW}$1${CL}"; }
msg_error() { stop_spinner; echo -e " ${CROSS} ${RD}$1${CL}"; }
msg_log() { echo -e "   \e[2m$1${CL}"; }

# Everything that is not a status message goes here instead of the screen.
LOG="/tmp/pinventory-lxc-$$.log"

# Runs a command in the container with a neutral locale (the host's LANG may not exist there).
ct() {
  pct exec "$CT_ID" -- env LANG=C.UTF-8 LC_ALL=C.UTF-8 LANGUAGE= DEBIAN_FRONTEND=noninteractive \
    APT_LISTCHANGES_FRONTEND=none "$@"
}

show_log_tail() {
  [[ -s $LOG ]] || return 0
  msg_log "Last lines of ${LOG}:"
  tail -n 12 "$LOG" | while IFS= read -r l; do msg_log "$l"; done
}
die() { msg_error "$1"; exit 1; }
trap 'stop_spinner; msg_error "Failed in line $LINENO: $BASH_COMMAND"; show_log_tail' ERR
trap 'stop_spinner; printf "\e[?25h"' EXIT

setting() { printf " ${INFO} %-18s ${BGN}%s${CL}\n" "$1" "$2"; }

# ---- checks --------------------------------------------------------------------
checks() {
  [[ $EUID -eq 0 ]] || die "Please run this script as root on the Proxmox host."
  command -v pveversion >/dev/null || die "This script must run on a Proxmox VE host."
  command -v pct >/dev/null || die "'pct' not found – is this a Proxmox VE host?"
  command -v whiptail >/dev/null || die "'whiptail' is missing (apt install whiptail)."
  [[ $(uname -m) == "x86_64" ]] || die "Proxmox VE on $(uname -m) is not supported by this script."
}

pick_storage() {
  # $1 = content type (rootdir | vztmpl), $2 = dialog title
  local content=$1 title=$2 list=() name type free
  while read -r name type _ _ _ free _; do
    [[ $name == Name ]] && continue
    list+=("$name" "$(printf '%-8s %8s GB free' "$type" "$((free / 1024 / 1024))")")
  done < <(pvesm status -content "$content" 2>/dev/null)
  [[ ${#list[@]} -gt 0 ]] || die "No storage found for content '${content}'."
  if [[ ${#list[@]} -eq 2 ]]; then echo "${list[0]}"; return; fi
  whiptail --backtitle "$BACKTITLE" --title "$title" --menu "Choose the storage:" 16 60 6 "${list[@]}" 3>&1 1>&2 2>&3
}

# ---- settings ------------------------------------------------------------------
default_settings() {
  CT_ID=$(pvesh get /cluster/nextid)
}

advanced_settings() {
  local value
  CT_ID=$(whiptail --backtitle "$BACKTITLE" --title "Container ID" --inputbox "Container ID:" 8 58 "$(pvesh get /cluster/nextid)" 3>&1 1>&2 2>&3) || exit 0
  CT_HOSTNAME=$(whiptail --backtitle "$BACKTITLE" --title "Hostname" --inputbox "Hostname:" 8 58 "$CT_HOSTNAME" 3>&1 1>&2 2>&3) || exit 0
  CT_DISK=$(whiptail --backtitle "$BACKTITLE" --title "Disk size" --inputbox "Disk size in GB:" 8 58 "$CT_DISK" 3>&1 1>&2 2>&3) || exit 0
  CT_CORES=$(whiptail --backtitle "$BACKTITLE" --title "CPU cores" --inputbox "CPU cores:" 8 58 "$CT_CORES" 3>&1 1>&2 2>&3) || exit 0
  CT_RAM=$(whiptail --backtitle "$BACKTITLE" --title "Memory" --inputbox "Memory in MB:" 8 58 "$CT_RAM" 3>&1 1>&2 2>&3) || exit 0
  CT_BRIDGE=$(whiptail --backtitle "$BACKTITLE" --title "Network bridge" --inputbox "Bridge:" 8 58 "$CT_BRIDGE" 3>&1 1>&2 2>&3) || exit 0
  value=$(whiptail --backtitle "$BACKTITLE" --title "IP address" --inputbox \
    "IPv4 address with CIDR (e.g. 192.168.1.50/24)\nor 'dhcp':" 10 58 "$CT_NET" 3>&1 1>&2 2>&3) || exit 0
  CT_NET=$value
  if [[ $CT_NET != dhcp ]]; then
    CT_GATEWAY=$(whiptail --backtitle "$BACKTITLE" --title "Gateway" --inputbox "Gateway IP:" 8 58 "" 3>&1 1>&2 2>&3) || exit 0
  fi
  CT_VLAN=$(whiptail --backtitle "$BACKTITLE" --title "VLAN" --inputbox "VLAN tag (empty = none):" 8 58 "" 3>&1 1>&2 2>&3) || exit 0
  if whiptail --backtitle "$BACKTITLE" --title "Container type" --yesno "Create an unprivileged container? (recommended)" 8 58; then
    CT_UNPRIVILEGED=1
  else
    CT_UNPRIVILEGED=0
  fi
  APP_PORT=$(whiptail --backtitle "$BACKTITLE" --title "Port" --inputbox "Pinventory HTTP port:" 8 58 "$APP_PORT" 3>&1 1>&2 2>&3) || exit 0
  CHANNEL=$(whiptail --backtitle "$BACKTITLE" --title "Release channel" --radiolist "Which version should be installed?" 12 70 2 \
    "stable" "Latest release (recommended)" ON \
    "dev" "Current development build" OFF 3>&1 1>&2 2>&3) || exit 0
  ROOT_PASSWORD=$(whiptail --backtitle "$BACKTITLE" --title "Root password" --passwordbox \
    "Root password for the container\n(empty = automatic login on the console):" 10 58 3>&1 1>&2 2>&3) || exit 0
}

choose_mode() {
  local mode
  mode=$(whiptail --backtitle "$BACKTITLE" --title "$APP LXC" --menu \
    "This creates a new LXC container with ${APP}.\n\nDefault: Debian 12, ${CT_CORES} core, ${CT_RAM} MB RAM, ${CT_DISK} GB disk, DHCP, port ${APP_PORT}." \
    16 70 3 \
    "1" "Default settings" \
    "2" "Advanced settings" \
    "3" "Cancel" 3>&1 1>&2 2>&3) || exit 0
  case $mode in
    1) default_settings ;;
    2) advanced_settings ;;
    *) exit 0 ;;
  esac
  CT_STORAGE=$(pick_storage rootdir "Container storage") || exit 0
  TEMPLATE_STORAGE=$(pick_storage vztmpl "Template storage") || exit 0

  [[ $CT_ID =~ ^[0-9]+$ ]] || die "Invalid container ID: $CT_ID"
  if pct status "$CT_ID" &>/dev/null || qm status "$CT_ID" &>/dev/null; then die "ID ${CT_ID} is already in use."; fi
  [[ $CT_HOSTNAME =~ ^[a-zA-Z0-9-]+$ ]] || die "Invalid hostname: $CT_HOSTNAME"

  header
  echo -e " ${BOLD}Settings${CL}"
  setting "Container ID" "$CT_ID"
  setting "Hostname" "$CT_HOSTNAME"
  setting "Type" "$([[ $CT_UNPRIVILEGED == 1 ]] && echo unprivileged || echo privileged)"
  setting "Resources" "${CT_CORES} core(s), ${CT_RAM} MB RAM, ${CT_DISK} GB"
  setting "Network" "${CT_BRIDGE}, ${CT_NET}${CT_GATEWAY:+ via $CT_GATEWAY}${CT_VLAN:+, VLAN $CT_VLAN}"
  setting "Storage" "${CT_STORAGE} (templates: ${TEMPLATE_STORAGE})"
  setting "Port" "$APP_PORT"
  setting "Channel" "$CHANNEL"
  echo
}

# ---- build ---------------------------------------------------------------------
download_template() {
  msg_info "Updating the template list"
  pveam update >/dev/null 2>&1 || true
  TEMPLATE=$(pveam available --section system | awk '/debian-12-standard/ {print $2}' | sort -V | tail -n1)
  [[ -n $TEMPLATE ]] || die "No Debian 12 template found (pveam available)."
  msg_ok "Using template ${TEMPLATE}"
  if ! pveam list "$TEMPLATE_STORAGE" | grep -q "$TEMPLATE"; then
    msg_info "Downloading ${TEMPLATE}"
    pveam download "$TEMPLATE_STORAGE" "$TEMPLATE" >>"$LOG" 2>&1
    msg_ok "Downloaded ${TEMPLATE}"
  fi
}

create_container() {
  local net="name=eth0,bridge=${CT_BRIDGE},ip=${CT_NET}"
  [[ -n $CT_GATEWAY ]] && net+=",gw=${CT_GATEWAY}"
  [[ -n $CT_VLAN ]] && net+=",tag=${CT_VLAN}"
  local args=(
    --hostname "$CT_HOSTNAME"
    --cores "$CT_CORES" --memory "$CT_RAM" --swap "$CT_SWAP"
    --rootfs "${CT_STORAGE}:${CT_DISK}"
    --net0 "$net"
    --unprivileged "$CT_UNPRIVILEGED"
    --features nesting=1
    --onboot 1
    --ostype debian
    --tags "pinventory"
    --description "<div align='center'><h2>Pinventory</h2><p>Inventory management for electronic components</p><p><a href='https://pinventory.cuban8io.net'>Website</a> · <a href='https://github.com/${REPO}'>GitHub</a></p><p>Update: <code>update</code> · Dev build: <code>update --dev</code></p></div>"
  )
  [[ -n $ROOT_PASSWORD ]] && args+=(--password "$ROOT_PASSWORD")

  msg_info "Creating LXC container ${CT_ID}"
  pct create "$CT_ID" "${TEMPLATE_STORAGE}:vztmpl/${TEMPLATE}" "${args[@]}" >>"$LOG" 2>&1
  msg_ok "Created LXC container ${CT_ID}"

  msg_info "Starting the container"
  pct start "$CT_ID" >>"$LOG" 2>&1
  for _ in $(seq 1 30); do
    pct exec "$CT_ID" -- getent hosts github.com &>/dev/null && break
    sleep 2
  done
  pct exec "$CT_ID" -- getent hosts github.com &>/dev/null || die "The container has no internet connection (DNS)."
  msg_ok "Started the container (network ready)"

  if [[ -z $ROOT_PASSWORD ]]; then
    # Like the community helper scripts: log in on the Proxmox console without a password.
    ct bash -c "mkdir -p /etc/systemd/system/container-getty@1.service.d && cat >/etc/systemd/system/container-getty@1.service.d/override.conf <<'EOF'
[Service]
ExecStart=
ExecStart=-/sbin/agetty --autologin root --noclear --keep-baud tty%I 115200,38400,9600 \$TERM
EOF
systemctl daemon-reload; systemctl restart container-getty@1.service" >>"$LOG" 2>&1 || true
  fi
}

setup_os() {
  local apt_opts="-o Dpkg::Options::=--force-confdef -o Dpkg::Options::=--force-confold"

  msg_info "Setting up the locale"
  # The console inherits LANG=en_US.UTF-8 from the host – generate it so tools stop warning.
  ct bash -c "apt-get update -qq && apt-get install -y -qq ${apt_opts} locales \
    && sed -i 's/^# *\(en_US.UTF-8 UTF-8\)/\1/' /etc/locale.gen && locale-gen \
    && update-locale LANG=en_US.UTF-8" >>"$LOG" 2>&1
  msg_ok "Set up the locale (en_US.UTF-8)"

  msg_info "Updating the container OS"
  ct bash -c "apt-get -y -qq ${apt_opts} dist-upgrade && apt-get install -y -qq ${apt_opts} curl ca-certificates" >>"$LOG" 2>&1
  msg_ok "Updated the container OS"
}

# Runs the installer inside the container and renders its progress (lines starting with @@).
install_app() {
  local flags="--port ${APP_PORT}" line status=0
  [[ $CHANNEL == dev ]] && flags+=" --dev"
  ct curl -fsSL "${RAW}/deploy/install.sh" -o /root/pinventory-install.sh >>"$LOG" 2>&1 \
    || die "Could not download the installer inside the container."

  set +e
  while IFS= read -r line; do
    case $line in
      "@@INFO "*) msg_info "${line#@@INFO }" ;;
      "@@OK "*) msg_ok "${line#@@OK }" ;;
      "@@WARN "*) msg_warn "${line#@@WARN }" ;;
      "@@ERROR "*) msg_error "${line#@@ERROR }" ;;
      "@@LOG "*) stop_spinner; msg_log "${line#@@LOG }" ;;
      *) echo "$line" >>"$LOG" ;;
    esac
  done < <(ct env PINVENTORY_EMBEDDED=1 bash /root/pinventory-install.sh install ${flags} 2>&1; echo "@@EXIT $?")
  stop_spinner
  set -e

  ct rm -f /root/pinventory-install.sh >/dev/null 2>&1 || true
  ct systemctl is-active -q pinventory \
    || die "Pinventory is not running in the container – check with: pct enter ${CT_ID}, then 'pinventory logs'."
}

finish() {
  local ip code
  ip=$(pct exec "$CT_ID" -- hostname -I 2>/dev/null | awk '{print $1}')
  code=$(pct exec "$CT_ID" -- cat /var/lib/pinventory/setup-code.txt 2>/dev/null | tr -d '[:space:]')
  rm -f "$LOG"
  echo
  echo -e "  ${GN}${APP} is ready!${CL}"
  echo
  echo -e "  ${BOLD}Open${CL}        ${BL}http://${ip:-<container-ip>}:${APP_PORT}${CL}"
  echo -e "  ${BOLD}Update${CL}      ${BL}pct enter ${CT_ID}${CL}, then ${BL}update${CL}   \e[2m(development build: update --dev)${CL}"
  echo -e "  ${BOLD}Data${CL}        /var/lib/pinventory in container ${CT_ID}  \e[2m(database backup before every update)${CL}"
  if [[ -n $code ]]; then
    echo -e "  ${BOLD}Setup code${CL}  ${GN}${code}${CL}   \e[2m(needed to create the first account)${CL}"
  fi
  echo
}

main() {
  header
  checks
  whiptail --backtitle "$BACKTITLE" --title "$APP LXC" --yesno "Create a new ${APP} LXC container?" 8 58 || exit 0
  choose_mode
  download_template
  create_container
  setup_os
  install_app
  finish
}

main "$@"

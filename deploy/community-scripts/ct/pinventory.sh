#!/usr/bin/env bash
_CS_DEFAULT_URL="https://raw.githubusercontent.com/community-scripts/DevScripts/main"
_cs_boot="${COMMUNITY_SCRIPTS_CORE_DIR:-$(dirname "${BASH_SOURCE[0]}")/../../core}/core/build.func"
source "$_cs_boot" 2>/dev/null || source <(curl -fsSL "${COMMUNITY_SCRIPTS_CORE_URL:-https://raw.githubusercontent.com/community-scripts/core/main}/core/build.func")
# Copyright (c) 2021-2026 community-scripts ORG
# Author: Niklas Fischbach (cuban8IO)
# License: MIT | https://github.com/community-scripts/DevScripts/raw/main/LICENSE
# Source: https://github.com/cuban8IO/pinventory

APP="Pinventory"
var_tags="${var_tags:-inventory;electronics}"
var_cpu="${var_cpu:-1}"
var_ram="${var_ram:-1024}"
var_disk="${var_disk:-4}"
var_os="${var_os:-debian}"
var_version="${var_version:-13}"
#var_arm64="${var_arm64:-no}" # unset = ask the user; set yes/no only when verified
var_unprivileged="${var_unprivileged:-1}"

header_info "$APP"
variables
color
catch_errors

function update_script() {
  header_info
  check_container_storage
  check_container_resources

  if [[ ! -d /opt/pinventory ]]; then
    msg_error "No ${APP} Installation Found!"
    exit
  fi

  if check_for_gh_release "pinventory" "cuban8IO/pinventory"; then
    msg_info "Stopping Pinventory"
    systemctl stop pinventory
    msg_ok "Stopped Pinventory"

    CLEAN_INSTALL=1 fetch_and_deploy_gh_release "pinventory" "cuban8IO/pinventory" "prebuild" "latest" "/opt/pinventory" "pinventory-linux-$(arch_resolve "x64" "arm64").tar.gz"

    msg_info "Starting Pinventory"
    systemctl start pinventory
    msg_ok "Started Pinventory"
    msg_ok "Updated successfully!"
  fi
  exit
}

start
build_container
description

msg_ok "Completed Successfully!\n"
echo -e "${CREATING}${GN}${APP} setup has been successfully initialized!${CL}"
echo -e "${INFO}${YW}Access it using the following URL:${CL}"
echo -e "${GATEWAY}${BGN}http://${IP}:5285${CL}"
echo -e "${INFO}${YW}Setup code for the first account: /opt/pinventory_data/setup-code.txt (inside the container)${CL}"

#!/usr/bin/env bash

# Copyright (c) 2021-2026 community-scripts ORG
# Author: Niklas Fischbach (cuban8IO)
# License: MIT | https://github.com/community-scripts/DevScripts/raw/main/LICENSE
# Source: https://github.com/cuban8IO/pinventory

source /dev/stdin <<<"$FUNCTIONS_FILE_PATH"
color
verb_ip6
catch_errors
setting_up_container
network_check
update_os

msg_info "Installing Dependencies"
$STD apt install -y libicu76
msg_ok "Installed Dependencies"

fetch_and_deploy_gh_release "pinventory" "cuban8IO/pinventory" "prebuild" "latest" "/opt/pinventory" "pinventory-linux-$(arch_resolve "x64" "arm64").tar.gz"

msg_info "Configuring Pinventory"
mkdir -p /opt/pinventory_data
cat <<EOF >/opt/pinventory_data/.env
ASPNETCORE_URLS=http://0.0.0.0:5285
ASPNETCORE_ENVIRONMENT=Production
Pinventory__DataDirectory=/opt/pinventory_data
PINVENTORY_DEPLOYMENT=lxc
DOTNET_CLI_TELEMETRY_OPTOUT=1
EOF
chmod 600 /opt/pinventory_data/.env
msg_ok "Configured Pinventory"

msg_info "Creating Service"
cat <<EOF >/etc/systemd/system/pinventory.service
[Unit]
Description=Pinventory
After=network-online.target
Wants=network-online.target

[Service]
Type=simple
User=root
WorkingDirectory=/opt/pinventory
EnvironmentFile=/opt/pinventory_data/.env
ExecStart=/opt/pinventory/Pinventory
Restart=on-failure
RestartSec=5

[Install]
WantedBy=multi-user.target
EOF
systemctl enable -q --now pinventory
msg_ok "Created Service"

motd_ssh
customize
cleanup_lxc

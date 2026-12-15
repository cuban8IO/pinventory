# Proxmox VE Community Scripts

Scripts in the format of [community-scripts](https://community-scripts.org) (Proxmox VE Helper-Scripts), ready to be
submitted once Pinventory meets their requirements. Until then, the Proxmox script in [`../proxmox`](../proxmox) is the
supported way to install Pinventory in an LXC container.

| File | Goes to in [community-scripts/DevScripts](https://github.com/community-scripts/DevScripts) |
| ---- | ---- |
| `ct/pinventory.sh` | `ct/pinventory.sh` – creates the container, contains `update_script` |
| `install/pinventory-install.sh` | `install/pinventory-install.sh` – runs inside the container |
| `json/pinventory.json` | `json/pinventory.json` – metadata for the website |

What the scripts do: Debian 13, unprivileged, 1 core, 1 GB RAM, 4 GB disk. The self-contained release package
`pinventory-linux-x64.tar.gz` (or `-arm64`) goes to `/opt/pinventory` via `fetch_and_deploy_gh_release`, data and the
`.env` file to `/opt/pinventory_data`, port 5285, systemd service `pinventory` running as root (the container is the
isolation boundary). `update` inside the container replaces `/opt/pinventory` with the latest release and keeps
`/opt/pinventory_data`.

They differ from `../proxmox/pinventory.sh` on purpose, because community-scripts does not accept the things it does:
no separate service user, no own download or checksum logic, no `pinventory` helper command, no `update --dev`.

## Requirements for submission (checked automatically)

- [ ] At least **1,000 stars** on GitHub
- [ ] Project at least **6 months** old (repository created 2026-11-25 → earliest 2027-05-25)
- [ ] Latest release not older than 6 months, actively maintained
- [x] Self-hosted, official release packages

A script request in ProxmoxVE and a PR in DevScripts that do not meet these are closed by a bot unless an exception is
justified with "a clearly verifiable, significant public adoption signal".

## Test on your own Proxmox VE host

`COMMUNITY_SCRIPTS_URL` makes the engine load `install/pinventory-install.sh` from this repository instead of
DevScripts. Replace `main` with a branch name to test a branch.

```bash
export COMMUNITY_SCRIPTS_URL=https://raw.githubusercontent.com/cuban8IO/pinventory/main/deploy/community-scripts
bash -c "$(curl -fsSL "$COMMUNITY_SCRIPTS_URL/ct/pinventory.sh")"
```

Then check:

1. The URL printed at the end opens the setup page; the code is in `/opt/pinventory_data/setup-code.txt`.
2. `systemctl status pinventory` is active, `systemctl --failed` lists nothing.
3. Update: in the container, `echo "1.0.0" > ~/.pinventory`, then run `update`. It must end with
   "Updated successfully!", and the data must still be there afterwards.
4. arm64 (e.g. Raspberry Pi with Proxmox port): only if this works, set `var_arm64="${var_arm64:-yes}"` in the ct
   script and `"architectures": ["amd64", "arm64"]` in the JSON.

## Submitting

1. Fork [community-scripts/DevScripts](https://github.com/community-scripts/DevScripts), create a branch
   (`feat/pinventory`) and copy the three files to the paths above.
2. Set `date_created` in the JSON to the day of submission. Read the current
   [`AGENTS.md`](https://github.com/community-scripts/DevScripts/blob/main/AGENTS.md) and adjust the scripts if the
   rules have changed since 2026-12.
3. Open the PR with their template:
   - Type: "🆕 New script", category CT, platform Proxmox VE, arm64 as tested.
   - Tick the *Application Requirements* only when they are really met.
   - *AI Assistance*: these scripts were written with AI help and must be declared as such.
   - Description in 2–5 sentences, naming the source: "Installs the self-contained release packages from GitHub
     Releases, set up like `deploy/install.sh` of the project."
4. Their CI builds the script on Proxmox VE, Incus and ARM64 and runs the update test. After the merge, the script is
   tested by the community and later moved to ProxmoxVE by the maintainers.

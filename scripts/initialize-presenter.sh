#!/bin/sh
set -eu
if ! azd env get-value WORKSHOP_PRESENTER_PASSWORD >/dev/null 2>&1; then
    password=$(openssl rand -hex 24)
    azd env set WORKSHOP_PRESENTER_PASSWORD "$password"
fi
printf '%s\n' 'Presenter password saved in the ignored .azure environment. Retrieve privately with azd env get-value WORKSHOP_PRESENTER_PASSWORD.'

#!/bin/sh

# Replace the API URL in appsettings.json with the environment variable
if [ ! -z "$API_BASE_URL" ]; then
    echo "Updating API Base URL to: $API_BASE_URL"
    sed -i "s|__API_BASE_URL__|$API_BASE_URL|g" /usr/share/nginx/html/appsettings.json
fi

# Execute the passed command (usually nginx)
exec "$@"

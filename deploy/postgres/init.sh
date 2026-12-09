#!/bin/bash
# Создаёт отдельную БД и отдельного пользователя для каждого сервиса.
# Выполняется только при первой инициализации тома pgdata.
set -euo pipefail

create_db() {
  local db="$1" user="$2" password="$3"
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname postgres <<EOSQL
CREATE USER $user WITH PASSWORD '$password';
CREATE DATABASE $db OWNER $user;
REVOKE CONNECT ON DATABASE $db FROM PUBLIC;
EOSQL
}

create_db identity_db    identity_user    "$IDENTITY_DB_PASSWORD"
create_db tournaments_db tournaments_user "$TOURNAMENTS_DB_PASSWORD"
create_db matches_db     matches_user     "$MATCHES_DB_PASSWORD"
create_db rating_db      rating_user      "$RATING_DB_PASSWORD"
create_db feed_db        feed_user        "$FEED_DB_PASSWORD"
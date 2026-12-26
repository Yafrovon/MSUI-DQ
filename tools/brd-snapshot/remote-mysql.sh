# Runs on the vmangos box under its login shell (POSIX sh). Reads the world-database
# connection string from mangosd.conf (host;port;user;password;database) and executes
# the SQL given on stdin in read-only batch mode (tab-separated, header row).
# No secret is printed and none travels in argv: the password reaches mysql via MYSQL_PWD.
set -eu
CONF="$HOME/vmangos/run/etc/mangosd.conf"
LINE=$(grep -E '^[[:space:]]*WorldDatabase.Info[[:space:]]*=' "$CONF" | head -1)
VAL=${LINE#*=}
VAL=$(printf '%s' "$VAL" | sed -e 's/^[[:space:]]*"//' -e 's/"[[:space:]]*$//')
oldIFS=$IFS; IFS=';'; set -- $VAL; IFS=$oldIFS
H=$1; P=$2; U=$3; PW=$4; DB=$5
MYSQL_PWD="$PW"; export MYSQL_PWD
if [ "$H" = "." ]; then HOSTARGS="--protocol=socket"; else HOSTARGS="-h $H -P $P"; fi
echo "remote-mysql: $H:$P user=$U db=$DB (read-only batch)" >&2
exec mysql -B --default-character-set=utf8 $HOSTARGS -u "$U" "$DB"

-- Executed by the PostgreSQL image only on a fresh demonstration volume.
\getenv app_password APP_DB_PASSWORD
BEGIN;
CREATE ROLE wealthflow_app LOGIN PASSWORD :'app_password';
ALTER DATABASE wealthflow_demo OWNER TO wealthflow_app;
COMMIT;

namespace AutoCar.Api.Data;

public static class PostgresInfrastructure
{
    public const string Sql = """
        CREATE FUNCTION autocar.refresh_row_version() RETURNS trigger
        LANGUAGE plpgsql SET search_path = pg_catalog AS $body$
        BEGIN
            NEW."RowVersion" := decode(md5(random()::text || clock_timestamp()::text), 'hex');
            RETURN NEW;
        END;
        $body$;

        CREATE TRIGGER autocar_row_version BEFORE INSERT OR UPDATE ON autocar."CarVariants"
          FOR EACH ROW EXECUTE FUNCTION autocar.refresh_row_version();
        CREATE TRIGGER autocar_row_version BEFORE INSERT OR UPDATE ON autocar."CarInventories"
          FOR EACH ROW EXECUTE FUNCTION autocar.refresh_row_version();
        CREATE TRIGGER autocar_row_version BEFORE INSERT OR UPDATE ON autocar."Orders"
          FOR EACH ROW EXECUTE FUNCTION autocar.refresh_row_version();
        CREATE TRIGGER autocar_row_version BEFORE INSERT OR UPDATE ON autocar."RefreshSessions"
          FOR EACH ROW EXECUTE FUNCTION autocar.refresh_row_version();

        -- Preserve case-insensitive business uniqueness without changing the stored spelling or requiring extensions.
        CREATE UNIQUE INDEX "IX_Brands_Name_CI" ON autocar."Brands" (lower("Name"));
        CREATE UNIQUE INDEX "IX_CarModels_Brand_Name_CI" ON autocar."CarModels" ("BrandId", lower("Name"));
        CREATE UNIQUE INDEX "IX_CarVariants_Code_CI" ON autocar."CarVariants" (lower("Code"));
        CREATE UNIQUE INDEX "IX_AspNetUsers_Email_CI" ON autocar."AspNetUsers" (lower("Email"));
        CREATE UNIQUE INDEX "IX_Payments_Reference_CI" ON autocar."Payments" (lower("Reference"));

        -- Identity and business tables stay outside public. No direct browser read/write policies are created.
        REVOKE ALL ON SCHEMA autocar FROM PUBLIC;
        REVOKE ALL ON ALL TABLES IN SCHEMA autocar FROM PUBLIC;
        REVOKE ALL ON ALL SEQUENCES IN SCHEMA autocar FROM PUBLIC;
        REVOKE ALL ON FUNCTION autocar.refresh_row_version() FROM PUBLIC;
        DO $security$
        DECLARE t record; role_name text;
        BEGIN
            FOR t IN SELECT tablename FROM pg_tables WHERE schemaname = 'autocar'
                AND tablename <> '__EFMigrationsHistory' LOOP
                EXECUTE format('ALTER TABLE autocar.%I ENABLE ROW LEVEL SECURITY', t.tablename);
            END LOOP;
            FOREACH role_name IN ARRAY ARRAY['anon','authenticated'] LOOP
                IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = role_name) THEN
                    EXECUTE format('REVOKE ALL ON SCHEMA autocar FROM %I', role_name);
                    EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA autocar FROM %I', role_name);
                    EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA autocar FROM %I', role_name);
                END IF;
            END LOOP;
        END;
        $security$;
        """;
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SMS.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The institution now keeps its books in ETB. Rows written while the default was USD are relabelled so every
    /// balance, invoice and payment shares one currency (mixing them makes Money arithmetic throw).
    /// The amounts are NOT converted: this is for installs whose figures were always meant as birr (or demo data).
    /// Covers every text column whose name ends in "Currency", so no money column can be missed.
    /// </summary>
    public partial class RelabelCurrencyToEtb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL") return;

            migrationBuilder.Sql("""
                DO $$
                DECLARE col record;
                BEGIN
                    FOR col IN
                        SELECT table_name, column_name
                        FROM information_schema.columns
                        WHERE table_schema = current_schema()
                          AND column_name LIKE '%Currency'
                          AND data_type IN ('character varying', 'text', 'character')
                    LOOP
                        EXECUTE format('UPDATE %I SET %I = ''ETB'' WHERE %I = ''USD''',
                                       col.table_name, col.column_name, col.column_name);
                    END LOOP;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Not reversible: after this migration there is no record of which rows were USD.
        }
    }
}

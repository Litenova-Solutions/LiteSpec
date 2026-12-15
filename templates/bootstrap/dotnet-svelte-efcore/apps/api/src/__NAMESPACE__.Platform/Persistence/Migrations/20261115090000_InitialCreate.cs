using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace __NAMESPACE__.Platform.Persistence.Migrations;

/// <summary>
/// Creates the product tables: the check-in aggregate rows and the
/// transactional outbox rows staged in the same commit.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
[DbContext(typeof(__NAMESPACE__DbContext))]
[Migration("20261115090000_InitialCreate")]
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.CreateTable(
            name: "health_checks",
            columns: table => new
            {
                id = table.Column<string>(type: "TEXT", nullable: false),
                recorded_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                note = table.Column<string>(type: "TEXT", nullable: true),
                amount = table.Column<string>(type: "TEXT", nullable: true),
                state = table.Column<string>(type: "TEXT", nullable: false),
                version = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_health_checks", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "outbox_messages",
            columns: table => new
            {
                id = table.Column<string>(type: "TEXT", nullable: false),
                contract_name = table.Column<string>(type: "TEXT", nullable: false),
                contract_version = table.Column<int>(type: "INTEGER", nullable: false),
                payload = table.Column<string>(type: "TEXT", nullable: false),
                topic = table.Column<string>(type: "TEXT", nullable: true),
                handler = table.Column<string>(type: "TEXT", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                visible_after = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                status = table.Column<int>(type: "INTEGER", nullable: false),
                attempt_count = table.Column<int>(type: "INTEGER", nullable: false),
                lease_owner = table.Column<string>(type: "TEXT", nullable: true),
                lease_generation = table.Column<long>(type: "INTEGER", nullable: false),
                lease_expires_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                last_error = table.Column<string>(type: "TEXT", nullable: true),
                correlation_id = table.Column<string>(type: "TEXT", nullable: true),
                causation_id = table.Column<string>(type: "TEXT", nullable: true),
                tenant_id = table.Column<string>(type: "TEXT", nullable: true),
                idempotency_key = table.Column<string>(type: "TEXT", nullable: true),
                trace_context = table.Column<string>(type: "TEXT", nullable: true),
                published_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                last_attempted_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                first_failed_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                dead_lettered_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                last_lease_owner = table.Column<string>(type: "TEXT", nullable: true),
                error_type = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_messages", x => x.id);
            });

    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.DropTable(
            name: "health_checks");

        migrationBuilder.DropTable(
            name: "outbox_messages");
    }
}

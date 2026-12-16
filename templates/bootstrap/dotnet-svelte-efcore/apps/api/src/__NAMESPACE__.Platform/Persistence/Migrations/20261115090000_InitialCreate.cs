using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace __NAMESPACE__.Platform.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "health_checks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "TEXT", nullable: false),
                recorded_at = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                note = table.Column<string>(type: "TEXT", nullable: true),
                amount = table.Column<string>(type: "TEXT", nullable: true),
                state = table.Column<string>(type: "TEXT", nullable: false),
                version = table.Column<uint>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_health_checks", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "litebus_outbox_messages",
            columns: table => new
            {
                message_id = table.Column<Guid>(type: "TEXT", nullable: false),
                contract_name = table.Column<string>(type: "TEXT", nullable: false),
                contract_version = table.Column<int>(type: "INTEGER", nullable: false),
                payload = table.Column<string>(type: "TEXT", nullable: false),
                topic = table.Column<string>(type: "TEXT", nullable: true),
                handler = table.Column<string>(type: "TEXT", nullable: true),
                created_at = table.Column<long>(type: "INTEGER", nullable: false),
                visible_after = table.Column<long>(type: "INTEGER", nullable: true),
                status = table.Column<int>(type: "INTEGER", nullable: false),
                attempt_count = table.Column<int>(type: "INTEGER", nullable: false),
                lease_owner = table.Column<string>(type: "TEXT", nullable: true),
                lease_generation = table.Column<long>(type: "INTEGER", nullable: false),
                lease_expires_at = table.Column<long>(type: "INTEGER", nullable: true),
                last_error = table.Column<string>(type: "TEXT", nullable: true),
                correlation_id = table.Column<string>(type: "TEXT", nullable: true),
                causation_id = table.Column<string>(type: "TEXT", nullable: true),
                tenant_id = table.Column<string>(type: "TEXT", nullable: true),
                idempotency_key = table.Column<string>(type: "TEXT", nullable: true),
                trace_context = table.Column<string>(type: "TEXT", nullable: true),
                published_at = table.Column<long>(type: "INTEGER", nullable: true),
                last_attempted_at = table.Column<long>(type: "INTEGER", nullable: true),
                first_failed_at = table.Column<long>(type: "INTEGER", nullable: true),
                dead_lettered_at = table.Column<long>(type: "INTEGER", nullable: true),
                last_lease_owner = table.Column<string>(type: "TEXT", nullable: true),
                error_type = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_outbox_messages", x => x.message_id);
            });

        migrationBuilder.CreateIndex(
            name: "ix__lite_bus__outbox__created_at",
            table: "litebus_outbox_messages",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_litebus_outbox_messages_status_visible_after_lease_expires_at_created_at",
            table: "litebus_outbox_messages",
            columns: new[] { "status", "visible_after", "lease_expires_at", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_litebus_outbox_messages_tenant_id_idempotency_key",
            table: "litebus_outbox_messages",
            columns: new[] { "tenant_id", "idempotency_key" },
            unique: true,
            filter: "idempotency_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_litebus_outbox_messages_topic",
            table: "litebus_outbox_messages",
            column: "topic",
            filter: "topic IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "health_checks");

        migrationBuilder.DropTable(
            name: "litebus_outbox_messages");
    }
}

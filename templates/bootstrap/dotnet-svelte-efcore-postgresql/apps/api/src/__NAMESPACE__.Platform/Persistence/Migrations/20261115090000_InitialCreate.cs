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
        migrationBuilder.EnsureSchema(
            name: "health");

        migrationBuilder.CreateTable(
            name: "health_checks",
            schema: "health",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                payload = table.Column<string>(type: "jsonb", nullable: false),
                state = table.Column<string>(type: "text", nullable: false),
                xmin = table.Column<uint>(type: "xid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_health_checks", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "litebus_outbox_messages",
            columns: table => new
            {
                message_id = table.Column<Guid>(type: "uuid", nullable: false),
                attempt_count = table.Column<int>(type: "integer", nullable: true),
                causation_id = table.Column<string>(type: "text", nullable: true),
                contract_name = table.Column<string>(type: "text", nullable: false),
                contract_version = table.Column<int>(type: "integer", nullable: true),
                correlation_id = table.Column<string>(type: "text", nullable: true),
                created_at = table.Column<long>(type: "bigint", nullable: false),
                dead_lettered_at = table.Column<long?>(type: "bigint", nullable: true),
                error_type = table.Column<string>(type: "text", nullable: true),
                first_failed_at = table.Column<long?>(type: "bigint", nullable: true),
                handler = table.Column<string>(type: "text", nullable: true),
                idempotency_key = table.Column<string>(type: "text", nullable: true),
                last_attempted_at = table.Column<long?>(type: "bigint", nullable: true),
                last_error = table.Column<string>(type: "text", nullable: true),
                last_lease_owner = table.Column<string>(type: "text", nullable: true),
                lease_expires_at = table.Column<long?>(type: "bigint", nullable: true),
                lease_generation = table.Column<long>(type: "bigint", nullable: false),
                lease_owner = table.Column<string>(type: "text", nullable: true),
                payload = table.Column<string>(type: "text", nullable: false),
                published_at = table.Column<long?>(type: "bigint", nullable: true),
                status = table.Column<int>(type: "integer", nullable: true),
                tenant_id = table.Column<string>(type: "text", nullable: true),
                topic = table.Column<string>(type: "text", nullable: true),
                trace_context = table.Column<string>(type: "jsonb", nullable: true),
                visible_after = table.Column<long?>(type: "bigint", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_outbox_messages", x => x.message_id);
            });

        migrationBuilder.CreateTable(
            name: "litebus_audit_records",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "text", nullable: false),
                actor_display_name = table.Column<string>(type: "text", nullable: true),
                actor_id = table.Column<string>(type: "text", nullable: true),
                actor_kind = table.Column<string>(type: "text", nullable: true),
                actor_on_behalf_of = table.Column<string>(type: "text", nullable: true),
                category = table.Column<string>(type: "text", nullable: true),
                correlation_id = table.Column<string>(type: "text", nullable: true),
                duration = table.Column<long>(type: "bigint", nullable: true),
                failure_code = table.Column<string>(type: "text", nullable: true),
                hash = table.Column<string>(type: "text", nullable: true),
                hash_scheme = table.Column<string>(type: "text", nullable: true),
                message_type = table.Column<string>(type: "text", nullable: true),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                outcome = table.Column<string>(type: "text", nullable: true),
                previous_hash = table.Column<string>(type: "text", nullable: true),
                properties_json = table.Column<string>(type: "jsonb", nullable: true),
                reason = table.Column<string>(type: "text", nullable: true),
                segment = table.Column<string>(type: "text", nullable: false),
                sequence = table.Column<long>(type: "bigint", nullable: false),
                staged_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                target_id = table.Column<string>(type: "text", nullable: true),
                target_kind = table.Column<string>(type: "text", nullable: true),
                tenant_id = table.Column<string>(type: "text", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_audit_records", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "litebus_audit_segment_heads",
            columns: table => new
            {
                segment = table.Column<string>(type: "text", nullable: false),
                attributes_json = table.Column<string>(type: "jsonb", nullable: true),
                count = table.Column<long>(type: "bigint", nullable: true),
                expired = table.Column<bool>(type: "boolean", nullable: false),
                last_checkpoint_at = table.Column<DateTimeOffset?>(type: "timestamptz", nullable: true),
                last_checkpoint_sequence = table.Column<long>(type: "bigint", nullable: true),
                last_hash = table.Column<string>(type: "text", nullable: true),
                last_sequence = table.Column<long>(type: "bigint", nullable: true),
                opened_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                tenant_id = table.Column<string>(type: "text", nullable: true),
                version = table.Column<uint>(type: "integer", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_audit_segment_heads", x => x.segment);
            });

        migrationBuilder.CreateTable(
            name: "litebus_audit_checkpoints",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                count = table.Column<long>(type: "bigint", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                hash = table.Column<string>(type: "text", nullable: true),
                hash_scheme = table.Column<string>(type: "text", nullable: true),
                kind = table.Column<string>(type: "text", nullable: true),
                label = table.Column<string>(type: "text", nullable: true),
                last_publish_error = table.Column<string>(type: "text", nullable: true),
                publish_attempts = table.Column<int>(type: "integer", nullable: true),
                publish_state = table.Column<string>(type: "text", nullable: true),
                segment = table.Column<string>(type: "text", nullable: true),
                sequence = table.Column<long>(type: "bigint", nullable: true),
                signature_scheme = table.Column<string>(type: "text", nullable: true),
                signature_value = table.Column<string>(type: "text", nullable: true),
                signatures_json = table.Column<string>(type: "jsonb", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_audit_checkpoints", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "litebus_idempotency_keys",
            columns: table => new
            {
                idempotency_key = table.Column<string>(type: "text", nullable: false),
                claim_token = table.Column<string>(type: "text", nullable: true),
                claimed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                completed_at = table.Column<DateTimeOffset?>(type: "timestamptz", nullable: true),
                fingerprint = table.Column<string>(type: "text", nullable: true),
                is_completed = table.Column<bool>(type: "boolean", nullable: false),
                payload = table.Column<string>(type: "text", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_idempotency_keys", x => x.idempotency_key);
            });

        migrationBuilder.CreateTable(
            name: "litebus_recurring_leases",
            columns: table => new
            {
                lease_name = table.Column<string>(type: "text", nullable: false),
                acquired_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                holder = table.Column<string>(type: "text", nullable: true),
                renewed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_recurring_leases", x => x.lease_name);
            });

        migrationBuilder.CreateTable(
            name: "litebus_recurring_occurrences",
            columns: table => new
            {
                occurrence_key = table.Column<string>(type: "text", nullable: false),
                loop_name = table.Column<string>(type: "text", nullable: true),
                recorded_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                scheduled_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                tenant_id = table.Column<string>(type: "text", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_litebus_recurring_occurrences", x => x.occurrence_key);
            });

        migrationBuilder.CreateIndex(
            name: "ix__lite_bus__outbox__created_at",
            table: "litebus_outbox_messages",
            column: "created_at");

        migrationBuilder.CreateIndex(
            name: "ix_litebus_outbox_messages_topic",
            table: "litebus_outbox_messages",
            column: "topic",
            filter: "topic IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_litebus_outbox_messages_tenant_id_idempotency_key",
            table: "litebus_outbox_messages",
            columns: new[] { "tenant_id", "idempotency_key" },
            unique: true,
            filter: "idempotency_key IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_litebus_outbox_messages_status_visible_after_lease_expires_at_created_at",
            table: "litebus_outbox_messages",
            columns: new[] { "status", "visible_after", "lease_expires_at", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_litebus_audit_records_segment_sequence",
            table: "litebus_audit_records",
            columns: new[] { "segment", "sequence" },
            unique: true);

    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "litebus_recurring_occurrences");

        migrationBuilder.DropTable(
            name: "litebus_recurring_leases");

        migrationBuilder.DropTable(
            name: "litebus_idempotency_keys");

        migrationBuilder.DropTable(
            name: "litebus_audit_checkpoints");

        migrationBuilder.DropTable(
            name: "litebus_audit_segment_heads");

        migrationBuilder.DropTable(
            name: "litebus_audit_records");

        migrationBuilder.DropTable(
            name: "litebus_outbox_messages");

        migrationBuilder.DropTable(
            name: "health_checks",
            schema: "health");

    }
}

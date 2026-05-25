-- Runs once on first ClickHouse container boot.
-- Phase 3: analytics pipeline writes click events here via Kafka consumer.
CREATE TABLE IF NOT EXISTS default.clicks
(
    short_code LowCardinality(String),
    clicked_at DateTime,
    country    LowCardinality(String),
    referrer   String,
    user_agent String
)
ENGINE = MergeTree()
ORDER BY (short_code, clicked_at)
PARTITION BY toYYYYMM(clicked_at);

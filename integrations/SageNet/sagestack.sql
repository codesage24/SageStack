CREATE SCHEMA IF NOT EXISTS sagestack;
CREATE TABLE IF NOT EXISTS sagestack.games (
    id uuid PRIMARY KEY,
    name text NOT NULL,
    seats integer NOT NULL CHECK (seats >= 2),
    host text NOT NULL,
    players text[] NOT NULL,
    started boolean NOT NULL DEFAULT false,
    created_at timestamptz NOT NULL DEFAULT now(),
    CHECK (cardinality(players) BETWEEN 1 AND seats)
);
CREATE TABLE IF NOT EXISTS sagestack.decks (
    id uuid PRIMARY KEY,
    owner text NOT NULL,
    name text NOT NULL,
    cards text NOT NULL,
    revision integer NOT NULL DEFAULT 1
);
CREATE INDEX IF NOT EXISTS decks_owner ON sagestack.decks (owner);

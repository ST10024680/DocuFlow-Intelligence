-- SOFT DELETE / HIDE FLAGS
-- Run this once in Supabase SQL Editor.
-- These names match the C# model mapping used by the app.

ALTER TABLE document_history
ADD COLUMN IF NOT EXISTS hidden_by_user BOOLEAN NOT NULL DEFAULT false,
ADD COLUMN IF NOT EXISTS hidden_at TIMESTAMPTZ;

ALTER TABLE chat_feedback_history
ADD COLUMN IF NOT EXISTS hidden_by_user BOOLEAN NOT NULL DEFAULT false,
ADD COLUMN IF NOT EXISTS hidden_at TIMESTAMPTZ;

ALTER TABLE history_of_chat
ADD COLUMN IF NOT EXISTS hidden_by_user BOOLEAN NOT NULL DEFAULT false,
ADD COLUMN IF NOT EXISTS hidden_at TIMESTAMPTZ;

-- The game has sent these six events since the 2026-11 story rewrite, but neither this
-- check nor game-ingest-v2 allowed them. One such event made the whole batch fail with 400,
-- so play data was not stored and the questionnaire button showed 「接続を確認して…」 (2026-12-07).
alter table public.telemetry_events
  drop constraint if exists telemetry_events_name_allowed;

alter table public.telemetry_events
  add constraint telemetry_events_name_allowed check (
    event_name in (
      'session_started',
      'session_ended',
      'session_heartbeat',
      'research_mode_started',
      'scene_loaded',
      'tool_equipped',
      'tool_used',
      'quest_started',
      'objective_completed',
      'quest_completed',
      'progress_dirty',
      'story_content_notice_decision',
      'quiz_question_shown',
      'quiz_hint_viewed',
      'quiz_answered',
      'manual_flush',
      'story_line_shown',
      'knowledge_card_shown',
      'knowledge_card_done',
      'evidence_got',
      'voice_status',
      'idle_hint_shown'
    )
  );

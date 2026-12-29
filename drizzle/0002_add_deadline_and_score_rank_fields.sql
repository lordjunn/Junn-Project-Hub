ALTER TABLE `plan` ADD `time_mode` text DEFAULT 'days' NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `deadline_at` integer;--> statement-breakpoint
ALTER TABLE `plan` ADD `regular_event_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `regular_score_rank` text DEFAULT 'SS' NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `challenge_event_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `challenge_score_rank` text DEFAULT 'SS' NOT NULL;
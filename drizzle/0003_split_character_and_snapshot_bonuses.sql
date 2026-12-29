ALTER TABLE `plan` ADD `regular_character_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `regular_snapshot_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `challenge_character_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `challenge_snapshot_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
UPDATE `plan`
SET `regular_character_bonus_percent` = `regular_event_bonus_percent`,
	`regular_snapshot_bonus_percent` = `regular_event_bonus_percent`,
	`challenge_character_bonus_percent` = `challenge_event_bonus_percent`,
	`challenge_snapshot_bonus_percent` = `challenge_event_bonus_percent`;
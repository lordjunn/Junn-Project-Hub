ALTER TABLE `plan` ADD `skip_count` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `skip_bonus_percent` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `skip_snapshot_bonus_percent` integer DEFAULT 0 NOT NULL;
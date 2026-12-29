ALTER TABLE `plan` ADD `challenge_lives_per_play` integer DEFAULT 1 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` RENAME COLUMN `skip_flames_used` TO `skip_flames_per_day`;

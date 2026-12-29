ALTER TABLE `plan` ADD `event_point_checkpoints` text DEFAULT '[]' NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `current_badges` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `target_badges` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `badges_per_play` integer DEFAULT 1 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `badges_per_challenge_live` integer DEFAULT 1 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `badge_rewards` text DEFAULT '[]' NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `points_per_challenge_live` integer DEFAULT 1 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `current_challenge_points` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `challenge_spend_threshold` integer DEFAULT 1600 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `current_flames` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `flames_gained_per_day` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `ads_per_day` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
ALTER TABLE `plan` ADD `flames_per_play` integer DEFAULT 1 NOT NULL;
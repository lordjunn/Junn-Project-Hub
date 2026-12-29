ALTER TABLE `plan` ADD `skip_flames_used` integer DEFAULT 0 NOT NULL;--> statement-breakpoint
UPDATE `plan`
SET `skip_flames_used` = CASE `skip_count`
	WHEN 1 THEN 10
	WHEN 2 THEN 13
	WHEN 3 THEN 16
	ELSE 0
END;
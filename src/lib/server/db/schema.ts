import { sql } from 'drizzle-orm';
import { index, integer, sqliteTable, text } from 'drizzle-orm/sqlite-core';
import type { BadgeReward, ScoreRank, TimeMode } from '../../calculator';
import { user } from './auth.schema';

export const plan = sqliteTable(
	'plan',
	{
		id: text('id').primaryKey(),
		userId: text('user_id')
			.notNull()
			.references(() => user.id, { onDelete: 'cascade' }),
		name: text('name').notNull(),
		currentPoints: integer('current_points').notNull(),
		targetPoints: integer('target_points').notNull(),
		daysRemaining: integer('days_remaining').notNull(),
		timeMode: text('time_mode').$type<TimeMode>().notNull().default('days'),
		deadlineAt: integer('deadline_at'),
		pointsPerPlay: integer('points_per_play').notNull(),
		regularEventBonusPercent: integer('regular_event_bonus_percent').notNull().default(0),
		regularCharacterBonusPercent: integer('regular_character_bonus_percent')
			.notNull()
			.default(0),
		regularSnapshotBonusPercent: integer('regular_snapshot_bonus_percent')
			.notNull()
			.default(0),
		regularScoreRank: text('regular_score_rank').$type<ScoreRank>().notNull().default('SS'),
		eventPointCheckpoints: text('event_point_checkpoints', { mode: 'json' })
			.$type<number[]>()
			.notNull()
			.default([]),
		currentBadges: integer('current_badges').notNull().default(0),
		targetBadges: integer('target_badges').notNull().default(0),
		badgesPerPlay: integer('badges_per_play').notNull().default(1),
		badgesPerChallengeLive: integer('badges_per_challenge_live').notNull().default(1),
		badgeRewards: text('badge_rewards', { mode: 'json' })
			.$type<BadgeReward[]>()
			.notNull()
			.default([]),
		challengeEventBonusPercent: integer('challenge_event_bonus_percent').notNull().default(0),
		challengeCharacterBonusPercent: integer('challenge_character_bonus_percent')
			.notNull()
			.default(0),
		challengeSnapshotBonusPercent: integer('challenge_snapshot_bonus_percent')
			.notNull()
			.default(0),
		challengeScoreRank: text('challenge_score_rank').$type<ScoreRank>().notNull().default('SS'),
		pointsPerChallengeLive: integer('points_per_challenge_live').notNull().default(1),
		currentChallengePoints: integer('current_challenge_points').notNull().default(0),
		challengeSpendThreshold: integer('challenge_spend_threshold').notNull().default(1600),
		currentFlames: integer('current_flames').notNull().default(0),
		flamesGainedPerDay: integer('flames_gained_per_day').notNull().default(0),
		adsPerDay: integer('ads_per_day').notNull().default(0),
		flamesPerPlay: integer('flames_per_play').notNull().default(1),
		skipCount: integer('skip_count').notNull().default(0),
		skipBonusPercent: integer('skip_bonus_percent').notNull().default(0),
		skipSnapshotBonusPercent: integer('skip_snapshot_bonus_percent').notNull().default(0),
		skipScoreRank: text('skip_score_rank').$type<ScoreRank>().notNull().default('B'),
		createdAt: integer('created_at', { mode: 'timestamp_ms' })
			.default(sql`(cast(unixepoch('subsecond') * 1000 as integer))`)
			.notNull()
	},
	(table) => [index('plan_user_created_idx').on(table.userId, table.createdAt)]
);

export * from './auth.schema';

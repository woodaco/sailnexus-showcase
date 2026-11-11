import { render, screen } from '@testing-library/svelte';
import { describe, expect, it, vi } from 'vitest';
import AllJobsTable from '../AllJobsTable.svelte';
import FailedJobsTable from '../FailedJobsTable.svelte';
import RecurringJobsTable from '../RecurringJobsTable.svelte';
import type { SystemJobDto, SystemRecurringJobDto } from '../jobUtils';

// S17 (FIND-070): a Moderator sees the jobs but the server refuses trigger/retry/delete,
// so the page passes no write handlers and the tables must not offer those buttons.

const failedJob: SystemJobDto = {
	jobId: 'job-1',
	jobType: 'Background',
	method: 'ScrapeAll',
	status: 'Failed',
	failureCount: 2
};

const recurringJob: SystemRecurringJobDto = {
	id: 'recurring-1',
	method: 'ScrapeAll',
	cronExpression: '* * * * *',
	totalExecutions: 0,
	successfulExecutions: 0,
	failedExecutions: 0
};

const writeButtons = ['Trigger job', 'Retry job', 'Delete job', 'Run now'];

function queryWriteButtons() {
	return writeButtons.flatMap((label) => screen.queryAllByRole('button', { name: label }));
}

describe('system job tables — write actions follow the handlers given', () => {
	it('AllJobsTable shows trigger/retry/delete when handlers are given', () => {
		render(AllJobsTable, {
			jobs: [failedJob],
			expandedJobId: null,
			onExpand: vi.fn(),
			onTrigger: vi.fn(),
			onRetry: vi.fn(),
			onDelete: vi.fn()
		});
		expect(screen.getAllByRole('button', { name: 'Trigger job' }).length).toBeGreaterThan(0);
		expect(screen.getAllByRole('button', { name: 'Retry job' }).length).toBeGreaterThan(0);
		expect(screen.getAllByRole('button', { name: 'Delete job' }).length).toBeGreaterThan(0);
	});

	it('AllJobsTable hides every write action without handlers (Moderator)', () => {
		render(AllJobsTable, { jobs: [failedJob], expandedJobId: null, onExpand: vi.fn() });
		expect(queryWriteButtons()).toHaveLength(0);
	});

	it('FailedJobsTable hides retry/delete without handlers (Moderator)', () => {
		render(FailedJobsTable, { jobs: [failedJob], expandedJobId: null, onExpand: vi.fn() });
		expect(queryWriteButtons()).toHaveLength(0);
	});

	it('RecurringJobsTable hides "Run now" without a handler (Moderator)', () => {
		render(RecurringJobsTable, { jobs: [recurringJob], expandedJobId: null, onExpand: vi.fn() });
		expect(queryWriteButtons()).toHaveLength(0);
	});

	it('RecurringJobsTable shows "Run now" with a handler', () => {
		render(RecurringJobsTable, {
			jobs: [recurringJob],
			expandedJobId: null,
			onExpand: vi.fn(),
			onTrigger: vi.fn()
		});
		expect(screen.getAllByRole('button', { name: 'Run now' }).length).toBeGreaterThan(0);
	});
});

import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './types';

/** What the UI needs from a failed request: a sentence to show, and a trace id to quote. */
export interface ApiFailure {
  status: number;
  message: string;
  traceId?: string;
  /** Field errors from a 400, flattened into readable lines. */
  details: string[];
}

export function toFailure(error: unknown): ApiFailure {
  if (!(error instanceof HttpErrorResponse)) {
    return { status: 0, message: 'Something went wrong.', details: [] };
  }

  // status 0 means the request never reached the server.
  if (error.status === 0) {
    return { status: 0, message: 'Cannot reach the API. Is it running?', details: [] };
  }

  const problem = (error.error ?? {}) as ProblemDetails;

  const details = problem.errors
    ? Object.entries(problem.errors).flatMap(([field, messages]) =>
        messages.map((m) => (field.startsWith('$') ? m : `${field}: ${m}`)),
      )
    : [];

  return {
    status: error.status,
    message: details[0] ?? problem.detail ?? problem.title ?? fallback(error.status),
    traceId: problem.traceId,
    details,
  };
}

function fallback(status: number): string {
  switch (status) {
    case 403:
      return 'You do not have access to that.';
    case 404:
      return 'That record no longer exists.';
    case 409:
      return 'That conflicts with something already recorded.';
    default:
      return `Request failed (${status}).`;
  }
}

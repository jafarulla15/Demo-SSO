import { HttpErrorResponse } from '@angular/common/http';

/** RFC 9457 problem details as returned by the API. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  traceId?: string;
  /** Present on 400 validation errors: camelCase property name → messages. */
  errors?: Record<string, string[]>;
}

export function asProblem(error: unknown): ProblemDetails | null {
  if (error instanceof HttpErrorResponse && error.error && typeof error.error === 'object') {
    return error.error as ProblemDetails;
  }
  return null;
}

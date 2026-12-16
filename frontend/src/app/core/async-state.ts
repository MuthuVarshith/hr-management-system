import { signal } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiFailure, toFailure } from './errors';

/**
 * The loading / data / error bookkeeping every screen needs, in one place. Signals rather than
 * the async pipe because the app is zoneless: a signal write is what schedules a re-render.
 */
export class AsyncState<T> {
  readonly value = signal<T | null>(null);
  readonly error = signal<ApiFailure | null>(null);
  readonly loading = signal(false);

  /** True only on the first load, so a refresh does not replace the table with a skeleton. */
  readonly initialising = signal(true);

  load(source: Observable<T>, onSuccess?: (value: T) => void): void {
    this.loading.set(true);
    this.error.set(null);

    source.subscribe({
      next: (value) => {
        this.value.set(value);
        this.loading.set(false);
        this.initialising.set(false);
        onSuccess?.(value);
      },
      error: (err: unknown) => {
        this.error.set(toFailure(err));
        this.loading.set(false);
        this.initialising.set(false);
      },
    });
  }
}

/** The same bookkeeping for a write, which has no value to hold. */
export class ActionState {
  readonly error = signal<ApiFailure | null>(null);
  readonly busy = signal(false);
  readonly succeeded = signal(false);

  run<T>(source: Observable<T>, onSuccess?: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    this.succeeded.set(false);

    source.subscribe({
      next: (value) => {
        this.busy.set(false);
        this.succeeded.set(true);
        onSuccess?.(value);
      },
      error: (err: unknown) => {
        this.error.set(toFailure(err));
        this.busy.set(false);
      },
    });
  }
}

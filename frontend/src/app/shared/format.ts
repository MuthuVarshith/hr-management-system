import { Pipe, PipeTransform } from '@angular/core';

/** Dates arrive as yyyy-MM-dd from DateOnly; rendered without a timezone shift. */
@Pipe({ name: 'day' })
export class DayPipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    if (!value) return '—';
    const [y, m, d] = value.slice(0, 10).split('-');
    return y && m && d ? `${d}/${m}/${y}` : value;
  }
}

@Pipe({ name: 'moment' })
export class MomentPipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    if (!value) return '—';
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
  }
}

export function today(): string {
  return new Date().toISOString().slice(0, 10);
}

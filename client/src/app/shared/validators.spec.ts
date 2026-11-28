import { FormControl, FormGroup } from '@angular/forms';
import { maxTwoDecimals, nonNegative, notBeforeSibling, notFutureDate, taxNumber } from './validators';

describe('validators', () => {
  it('maxTwoDecimals accepts cents and rejects a third decimal', () => {
    expect(maxTwoDecimals(new FormControl(10))).toBeNull();
    expect(maxTwoDecimals(new FormControl(1234.56))).toBeNull();
    expect(maxTwoDecimals(new FormControl(0.07))).toBeNull();
    expect(maxTwoDecimals(new FormControl(null))).toBeNull();
    expect(maxTwoDecimals(new FormControl(1.005))).toEqual({ decimals: true });
  });

  it('notFutureDate allows today and past, rejects tomorrow', () => {
    const validator = notFutureDate(() => '2026-11-27');
    expect(validator(new FormControl('2026-11-27'))).toBeNull();
    expect(validator(new FormControl('2025-01-01'))).toBeNull();
    expect(validator(new FormControl(''))).toBeNull();
    expect(validator(new FormControl('2026-11-28'))).toEqual({ futureDate: true });
  });

  it('taxNumber allows empty, 10 and 11 digits only', () => {
    expect(taxNumber(new FormControl(''))).toBeNull();
    expect(taxNumber(new FormControl('1234567890'))).toBeNull();
    expect(taxNumber(new FormControl('12345678901'))).toBeNull();
    expect(taxNumber(new FormControl('123456789'))).toEqual({ taxNumber: true });
    expect(taxNumber(new FormControl('123456789012'))).toEqual({ taxNumber: true });
    expect(taxNumber(new FormControl('12345abcde'))).toEqual({ taxNumber: true });
  });

  it('nonNegative allows zero but not below', () => {
    expect(nonNegative(new FormControl(0))).toBeNull();
    expect(nonNegative(new FormControl(null))).toBeNull();
    expect(nonNegative(new FormControl(-0.01))).toEqual({ negative: true });
  });

  it('notBeforeSibling compares ISO dates and ignores empty values', () => {
    const group = new FormGroup({
      start: new FormControl('2026-12-10'),
      end: new FormControl('', notBeforeSibling('start', 'endBeforeStart')),
    });
    expect(group.controls.end.errors).toBeNull();
    group.controls.end.setValue('2026-12-01');
    expect(group.controls.end.errors).toEqual({ endBeforeStart: true });
    group.controls.end.setValue('2026-12-10');
    expect(group.controls.end.errors).toBeNull();
  });
});

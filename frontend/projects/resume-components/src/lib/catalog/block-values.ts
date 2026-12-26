export function webDestination(value: string): string | undefined {
  if (!/^https?:\/\//i.test(value)) return;
  const url = URL.parse(value);
  return url && !url.username && !url.password ? url.href : undefined;
}

/** Accept ISO dates at the precision supplied by the applicant. */
export function isPartialDate(value: string): boolean {
  if (!/^\d{4}(-\d{2}(-\d{2})?)?$/.test(value)) return false;
  const [year, month = 1, day = 1] = value.split('-').map(Number);
  const leap = year % 4 === 0 && (year % 100 !== 0 || year % 400 === 0);
  return (
    year > 0 &&
    month >= 1 &&
    month <= 12 &&
    day >= 1 &&
    day <= [31, leap ? 29 : 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31][month - 1]
  );
}

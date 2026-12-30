export function hostedReference(value: string | null): value is string {
  return value !== null && /^[a-f0-9]{64}$/.test(value);
}

export function hostedBundlePath(reference: string) {
  return '/v1/public/shares/' + reference;
}

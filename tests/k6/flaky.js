import http from 'k6/http';
import { check } from 'k6';

export const options = { vus: 1, iterations: 5, thresholds: { checks: ['rate==1'] } };

export function setup() {
  http.post(`${__ENV.BASE_URL || 'http://localhost:8080'}/provider/mode/flaky`);
}

export default function () {
  const response = http.post(
    `${__ENV.BASE_URL || 'http://localhost:8080'}/notifications`,
    JSON.stringify({
      correlationId: crypto.randomUUID(),
      destination: 'flaky@example.com',
      content: 'flaky',
    }),
    { headers: { 'Content-Type': 'application/json' } });
  check(response, { accepted: (r) => r.status === 202 });
}

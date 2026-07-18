import http from 'k6/http';
import { check } from 'k6';

const targetVus = Number(__ENV.TARGET_VUS || 25);

export const options = {
  stages: [
    { duration: __ENV.RAMP_UP || '15s', target: targetVus },
    { duration: __ENV.STEADY || '30s', target: targetVus },
    { duration: __ENV.RAMP_DOWN || '15s', target: 0 },
  ],
  thresholds: {
    http_req_failed: ['rate<0.01'],
    'http_req_duration{endpoint:notifications}': ['p(95)<500'],
  },
};

export function setup() {
  http.post(`${__ENV.BASE_URL || 'http://localhost:8080'}/provider/mode/success`);
}

export default function () {
  const response = http.post(
    `${__ENV.BASE_URL || 'http://localhost:8080'}/notifications`,
    JSON.stringify({
      correlationId: crypto.randomUUID(),
      destination: 'load@example.com',
      content: 'load',
    }),
    {
      headers: { 'Content-Type': 'application/json' },
      tags: { endpoint: 'notifications' },
    });
  check(response, { accepted: (r) => r.status === 202 });
}

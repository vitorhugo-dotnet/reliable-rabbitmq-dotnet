import http from 'k6/http';
import { check } from 'k6';

export const options = {
  vus: 1,
  iterations: 1,
  thresholds: { checks: ['rate==1'] },
};

export default function () {
  const baseUrl = __ENV.BASE_URL || 'http://localhost:8080';
  const mode = http.post(`${baseUrl}/provider/mode/success`);
  const response = http.post(`${baseUrl}/notifications`, JSON.stringify({
    correlationId: crypto.randomUUID(),
    destination: 'smoke@example.com',
    content: 'smoke',
  }), { headers: { 'Content-Type': 'application/json' } });

  check(mode, { 'success mode selected': (r) => r.status === 200 });
  check(response, { 'notification accepted': (r) => r.status === 202 });
}

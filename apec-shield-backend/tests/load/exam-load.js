// Backend prompt 09 §1 — load sanity: 300 concurrent attempts on one instance, SignalR heartbeats every 5 s,
// p95 of answer saves < 200 ms. Run against a dev/staging instance only — never production (it creates accounts).
//
//   k6 run -e BASE_URL=https://localhost:7266 -e ADMIN_USER=admin -e ADMIN_PASSWORD=... \
//          -e ADMIN_TOTP_SECRET=... -e INSECURE_TLS=1 tests/load/exam-load.js
//
// See README.md in this folder for the server settings the run needs (login rate limit per IP).
import http from 'k6/http';
import crypto from 'k6/crypto';
import encoding from 'k6/encoding';
import { check, fail } from 'k6';
import { Trend, Counter } from 'k6/metrics';
import { WebSocket } from 'k6/websockets';

const BASE = (__ENV.BASE_URL || 'https://localhost:7266').replace(/\/$/, '');
const STUDENTS = Number(__ENV.STUDENTS || 300);
const QUESTIONS = 10;
const RUN = `${Date.now().toString(36)}`; // unique suffix: the script can run repeatedly against one database
const RS = '\u001e'; // SignalR record separator

const answerSave = new Trend('answer_save_duration', true);
const hubErrors = new Counter('hub_errors');

export const options = {
  insecureSkipTLSVerify: __ENV.INSECURE_TLS === '1',
  setupTimeout: '15m',
  scenarios: {
    exam: { executor: 'per-vu-iterations', vus: STUDENTS, iterations: 1, maxDuration: '20m' },
  },
  thresholds: {
    'http_req_duration{name:answer_save}': ['p(95)<200'],
    answer_save_duration: ['p(95)<200'],
    'checks{check:answer saved}': ['rate>0.99'],
    hub_errors: ['count<3'],
  },
};

// ------------------------------------------------------------------------------------------------- helpers
function jar() {
  return http.cookieJar();
}

function csrfHeaders() {
  const cookies = jar().cookiesForURL(BASE);
  const token = cookies['XSRF-TOKEN'] ? cookies['XSRF-TOKEN'][0] : '';
  return { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': token, Origin: BASE };
}

function api(method, path, body, name) {
  const params = { headers: csrfHeaders(), tags: { name: name || path.replace(/[0-9a-f-]{36}/g, ':id') } };
  const payload = body === undefined ? null : JSON.stringify(body);
  return http.request(method, `${BASE}${path}`, payload, params);
}

// status: an exact code, or 'ok' for any 2xx
function expect(response, status, what) {
  const good = status === 'ok' ? response.status >= 200 && response.status < 300 : response.status === status;
  if (!good) {
    fail(`${what}: HTTP ${response.status} ${response.body}`);
  }
  return response;
}

function newSession() {
  jar().clear(BASE);
  expect(http.get(`${BASE}/api/v1/auth/csrf`), 200, 'csrf');
}

// RFC 6238 TOTP (SHA-1, 6 digits, 30 s) — the same algorithm as any authenticator app.
function base32Decode(text) {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
  const clean = text.replace(/=+$/, '').replace(/\s/g, '').toUpperCase();
  const bytes = [];
  let bits = 0;
  let value = 0;
  for (const ch of clean) {
    value = (value << 5) | alphabet.indexOf(ch);
    bits += 5;
    if (bits >= 8) {
      bytes.push((value >>> (bits - 8)) & 0xff);
      bits -= 8;
    }
  }
  return new Uint8Array(bytes).buffer;
}

function totp(sharedKey) {
  const counter = Math.floor(Date.now() / 1000 / 30);
  const message = new Uint8Array(8);
  let c = counter;
  for (let i = 7; i >= 0; i--) {
    message[i] = c & 0xff;
    c = Math.floor(c / 256);
  }
  const hex = crypto.hmac('sha1', base32Decode(sharedKey), message.buffer, 'hex');
  const digest = hex.match(/../g).map((h) => parseInt(h, 16));
  const offset = digest[19] & 0x0f;
  const code = (((digest[offset] & 0x7f) << 24) | (digest[offset + 1] << 16) | (digest[offset + 2] << 8) | digest[offset + 3]) % 1000000;
  return String(code).padStart(6, '0');
}

function randomPassword() {
  return `Ld!${encoding.b64encode(crypto.randomBytes(12), 'rawurl')}9a`;
}

function firstLogin(userName, temporaryPassword) {
  newSession();
  const login = expect(api('POST', '/api/v1/auth/login', { userName, password: temporaryPassword }, 'login'), 200, 'login');
  if (login.json('status') !== 'PasswordChangeRequired') {
    fail(`unexpected login status ${login.body}`);
  }
  const password = randomPassword();
  expect(api('POST', '/api/v1/auth/change-password', { currentPassword: temporaryPassword, newPassword: password }, 'change_password'),
    'ok', 'change password');
  return password;
}

// ------------------------------------------------------------------------------------------------- setup
function loginAdmin() {
  newSession();
  const login = expect(api('POST', '/api/v1/auth/login', { userName: __ENV.ADMIN_USER, password: __ENV.ADMIN_PASSWORD }), 200, 'admin login');
  if (login.json('status') === 'MfaRequired') {
    expect(api('POST', '/api/v1/auth/mfa/verify', { code: totp(__ENV.ADMIN_TOTP_SECRET) }), 200, 'admin mfa');
  }
}

function createUser(role, fullName, userName) {
  const created = expect(api('POST', '/api/v1/admin/users', { role, fullName, userName, preferredLanguage: 'ru' }, 'admin_create_user'),
    201, `create ${userName}`);
  return { id: created.json('user.id'), userName, temporaryPassword: created.json('temporaryPassword') };
}

function question(i) {
  return {
    type: 'SingleChoice',
    text: `Load question ${i}`,
    points: 1,
    options: [{ text: 'Right', isCorrect: true }, { text: 'Wrong', isCorrect: false }, { text: 'Also wrong', isCorrect: false }],
    answerKey: { type: 'choice' },
  };
}

export function setup() {
  if (!__ENV.ADMIN_USER || !__ENV.ADMIN_PASSWORD || !__ENV.ADMIN_TOTP_SECRET) {
    fail('ADMIN_USER, ADMIN_PASSWORD and ADMIN_TOTP_SECRET are required');
  }
  loginAdmin();
  const teacher = createUser('Teacher', 'Load Teacher', `load.teacher.${RUN}`);
  const students = [];
  for (let i = 1; i <= STUDENTS; i++) {
    students.push(createUser('Student', `Load Student ${i}`, `load.s${i}.${RUN}`));
  }
  const group = expect(api('POST', '/api/v1/admin/groups', { name: `LOAD-${RUN}`, admissionYear: 2025 }), 201, 'group').json('id');
  expect(api('POST', `/api/v1/admin/groups/${group}/members`, { studentIds: students.map((s) => s.id) }), 'ok', 'members');

  firstLogin(teacher.userName, teacher.temporaryPassword);
  const sharedKey = expect(api('POST', '/api/v1/auth/mfa/setup'), 200, 'mfa setup').json('sharedKey');
  expect(api('POST', '/api/v1/auth/mfa/enable', { code: totp(sharedKey) }), 'ok', 'mfa enable');

  const moduleId = expect(api('POST', '/api/v1/modules', { subjectName: 'Load test', code: `LT-${RUN}` }), 201, 'module').json('id');
  expect(api('POST', `/api/v1/modules/${moduleId}/students/add-group`, { groupId: group }), 'ok', 'assign group');
  const now = Date.now();
  const testId = expect(api('POST', `/api/v1/modules/${moduleId}/tests`, {
    title: `Load ${RUN}`,
    availableFrom: new Date(now - 60000).toISOString(),
    availableUntil: new Date(now + 3 * 3600000).toISOString(),
    durationMinutes: 60,
  }), 201, 'test').json('id');
  const questions = [];
  for (let i = 1; i <= QUESTIONS; i++) questions.push(question(i));
  expect(api('POST', `/api/v1/tests/${testId}/questions/bulk`, { questions }), 'ok', 'questions');
  expect(api('POST', `/api/v1/tests/${testId}/publish`), 'ok', 'publish');
  return { testId, students };
}

// ------------------------------------------------------------------------------------------------- one student
function connectHub(attemptId, onReady) {
  const query = `attemptId=${attemptId}&tabId=k6-${__VU}`;
  const negotiate = api('POST', `/hubs/exam/negotiate?negotiateVersion=1&${query}`, undefined, 'hub_negotiate');
  if (negotiate.status !== 200) {
    hubErrors.add(1);
    fail(`negotiate: ${negotiate.status}`);
  }
  const url = `${BASE.replace(/^http/, 'ws')}/hubs/exam?${query}&id=${negotiate.json('connectionToken')}`;
  const ws = new WebSocket(url, null, { headers: { Origin: BASE }, tags: { name: 'hub_exam' } });
  ws.addEventListener('open', () => {
    ws.send(JSON.stringify({ protocol: 'json', version: 1 }) + RS);
    const beat = () => ws.send(JSON.stringify({
      type: 1,
      target: 'Heartbeat',
      arguments: [{ visible: true, focused: true, fullscreen: true, clientTime: new Date().toISOString() }],
    }) + RS);
    beat();
    const interval = setInterval(beat, 5000);
    ws.addEventListener('close', () => clearInterval(interval));
    onReady(ws);
  });
  ws.addEventListener('message', (e) => {
    for (const frame of String(e.data).split(RS).filter((f) => f.length > 0)) {
      const message = JSON.parse(frame);
      if (message.type === 1 && message.target === 'AttemptTerminated') {
        hubErrors.add(1);
        console.error(`VU ${__VU}: attempt terminated by the server: ${JSON.stringify(message.arguments)}`);
      } else if (message.type === 7) {
        hubErrors.add(1);
      }
    }
  });
  ws.addEventListener('error', () => hubErrors.add(1));
}

function answer(attemptId, position) {
  const served = api('GET', `/api/v1/me/attempts/${attemptId}/questions/${position}`, undefined, 'question_get');
  const option = served.json('options').find((o) => o.text === 'Right');
  const saved = api('PUT', `/api/v1/me/attempts/${attemptId}/questions/${position}/answer`,
    { answer: { type: 'singleChoice', optionId: option.id }, clientSentAt: new Date().toISOString() }, 'answer_save');
  answerSave.add(saved.timings.duration);
  check(saved, { 'answer saved': (r) => r.status === 200 });
}

export default function (data) {
  const student = data.students[__VU - 1];
  firstLogin(student.userName, student.temporaryPassword);
  const started = expect(api('POST', `/api/v1/me/tests/${data.testId}/attempts`, {}, 'attempt_start'), 200, 'start');
  const attemptId = started.json('attemptId');

  connectHub(attemptId, (ws) => {
    let position = 0;
    // A student reads for 3–8 s per question; heartbeats keep running every 5 s meanwhile.
    const next = () => {
      position += 1;
      if (position > QUESTIONS) {
        const submit = api('POST', `/api/v1/me/attempts/${attemptId}/submit`, undefined, 'attempt_submit');
        check(submit, { submitted: (r) => r.status === 200 && r.json('score') === QUESTIONS });
        ws.close();
        return;
      }
      answer(attemptId, position);
      setTimeout(next, 3000 + Math.random() * 5000);
    };
    setTimeout(next, Math.random() * 5000); // spread the start
  });
}

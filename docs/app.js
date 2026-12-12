import { apiBaseUrl } from './config.js';
import { celebrate } from './confetti.js';

const byId = (id) => document.getElementById(id);
const params = new URLSearchParams(location.hash.slice(1));
const token = params.get('kod') ?? '';
const name = params.get('isim')?.trim().slice(0, 48);
const local = ['localhost', '127.0.0.1', '[::1]'].includes(location.hostname);
const demo = local && new URLSearchParams(location.search).get('demo') === '1';
const endpoint = (local ? location.origin : apiBaseUrl).replace(/\/$/, '');
const choices = byId('choices');
const buttons = [...choices.querySelectorAll('button')];
const status = byId('status');
const meeting = byId('meeting');
const input = byId('meeting-at');

if (name) byId('dedication').textContent = `${name}, bu davet sana özel`;

async function save(path, body) {
  if (demo) return { meetingAt: body.meetingAt };
  const response = await fetch(`${endpoint}/api/invitation/${path}`, {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify(body),
    signal: AbortSignal.timeout(12000),
    referrerPolicy: 'no-referrer'
  });
  if (response.ok) return response.json();
  if (response.status === 401) throw new Error('Bu davet bağlantısı geçerli değil.');
  if (response.status === 409) throw new Error('Bu davet için daha önce farklı bir seçim kaydedildi.');
  if (response.status === 400) throw new Error('Lütfen önümüzdeki bir yıl içinde, gelecekte bir saat seç.');
  if (response.status === 429) throw new Error('Biraz bekleyip tekrar deneyebilir misin?');
  throw new Error('Şu anda kaydedilemedi. Birazdan tekrar deneyebilirsin.');
}

function showError(error) {
  status.textContent = error instanceof TypeError || ['TimeoutError', 'AbortError'].includes(error.name)
    ? 'Bağlantı kurulamadı. Birazdan tekrar deneyebilirsin.'
    : error.message;
}

function localDateValue(date) {
  const localDate = new Date(date.getTime() - date.getTimezoneOffset() * 60000);
  return localDate.toISOString().slice(0, 16);
}

const dateFormat = new Intl.DateTimeFormat('tr-TR', { dateStyle: 'long', timeStyle: 'short' });
byId('zone').textContent = `Cihazının saat dilimi · ${dateFormat.resolvedOptions().timeZone}`;

function showMeeting(date) {
  meeting.hidden = true;
  byId('result-note').textContent = `Saat önerin kaydedildi. ${dateFormat.format(new Date(date))} 🤎`;
  byId('result-title').focus();
}

async function reply(answer) {
  buttons.forEach((button) => { button.disabled = true; });
  status.textContent = demo ? 'Önizleme · Kayıt yapılmaz.' : 'Cevabın kaydediliyor…';
  try {
    const saved = await save('response', { answer });
    choices.hidden = true;
    byId('result').hidden = false;
    const accepted = answer === 'yes';
    byId('result-title').textContent = accepted ? 'Gülümsettin beni! 🤎' : 'Belki bir başka gün 🌿';
    byId('result-note').textContent = accepted
      ? 'Teşekkür ederim. Seninle kahve içmeyi dört gözle bekliyorum.'
      : 'Cevap verdiğin için teşekkür ederim. Umarım günün güzel geçer.';
    byId('result-title').focus();
    if (accepted) {
      if (saved.meetingAt) showMeeting(saved.meetingAt);
      else {
        input.min = localDateValue(new Date(Date.now() + 60000));
        meeting.hidden = false;
      }
      celebrate(byId('confetti'));
    }
    if (!demo) status.textContent = '';
  } catch (error) {
    showError(error);
    buttons.forEach((button) => { button.disabled = false; });
  }
}

meeting.addEventListener('submit', async (event) => {
  event.preventDefault();
  const date = new Date(input.value);
  if (Number.isNaN(date.getTime()) || date.getTime() <= Date.now() || localDateValue(date) !== input.value) {
    status.textContent = 'Lütfen cihazının saat diliminde geçerli bir gelecek saati seç.';
    return;
  }
  const button = meeting.querySelector('button');
  button.disabled = true;
  input.disabled = true;
  status.textContent = demo ? 'Önizleme · Kayıt yapılmaz.' : 'Saat önerin kaydediliyor…';
  try {
    const offset = -date.getTimezoneOffset();
    const twoDigits = (number) => String(number).padStart(2, '0');
    const suffix = `${offset >= 0 ? '+' : '-'}${twoDigits(Math.floor(Math.abs(offset) / 60))}:${twoDigits(Math.abs(offset) % 60)}`;
    const saved = await save('meeting', { meetingAt: `${input.value}:00${suffix}` });
    showMeeting(saved.meetingAt);
    if (!demo) status.textContent = '';
  } catch (error) {
    showError(error);
  } finally {
    button.disabled = false;
    input.disabled = false;
  }
});

if (demo || (/^[a-f0-9]{64}$/.test(token) && (local || /^https:\/\//i.test(endpoint)))) {
  byId('yes').addEventListener('click', () => reply('yes'));
  byId('later').addEventListener('click', () => reply('later'));
  if (demo) status.textContent = 'Önizleme · Kayıt yapılmaz.';
} else {
  buttons.forEach((button) => { button.disabled = true; });
  status.textContent = 'Cevap vermek için sana gönderilen davet bağlantısını aç.';
}

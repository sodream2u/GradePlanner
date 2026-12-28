/* 대회 관리: 학급 사이트(대회 관리) 코드가 그대로 돌아가도록 필요한 도구(APP)를 학년 사이트에 맞춰 만듭니다.
 *  - 저장: Firestore 'data_contest' 컬렉션 (학년마다 따로). 목록 = index_<학년도>, 대회 = c_<id>
 *  - 학생 이름: 공개 자료에는 '김*수'처럼 가린 이름만 저장. 위쪽 🔒 단추로 페이지 비밀번호(명렬표용)를 넣으면
 *    보호된 명렬표에서 진짜 이름을 불러와 이 화면에서만 보여 줍니다.
 *  - 학생 번호(키) = 반 번호 × 100 + 번호 (예: 3반 7번 → 307)
 */
(() => {
'use strict';
const APP = window.APP = window.APP || {};
const $ = (s) => document.querySelector(s);

/* ---------- DOM 도우미 (학급 사이트와 같음) ---------- */
function h(tag, attrs, ...kids) {
  const el = document.createElement(tag);
  let value;
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v == null || v === false) continue;
    if (k === 'class') el.className = v;
    else if (k.startsWith('on')) el.addEventListener(k.slice(2), v);
    else if (k === 'value') value = v;
    else if (k === 'checked' || k === 'disabled' || k === 'selected') el[k] = !!v;
    else el.setAttribute(k, v === true ? '' : v);
  }
  kids.flat(Infinity).forEach((c) => { if (c != null && c !== false) el.append(c.nodeType ? c : document.createTextNode(String(c))); });
  if (value !== undefined) el.value = value;
  return el;
}
let toastTimer;
function toast(msg, isErr) {
  let t = $('#toast'); if (!t) { t = h('div', { id: 'toast', class: 'toast', hidden: true }); document.body.append(t); }
  t.textContent = msg; t.className = 'toast' + (isErr ? ' err' : ''); t.hidden = false;
  clearTimeout(toastTimer); toastTimer = setTimeout(() => (t.hidden = true), isErr ? 4000 : 2200);
}
const errMsg = (e) => (e && e.message ? '오류: ' + e.message : '오류: ' + e);
Object.assign(APP, { h, toast, errMsg, onClear: [], onRefresh: () => {}, pages: {}, S: { tab: 'contest' } });
APP.gcls = (g) => (g === '남' ? 'm' : g === '여' ? 'f' : '');
APP.loading = () => h('div', { class: 'card placeholder' }, '불러오는 중…');
const SVG = { trash: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 7h16M10 11v6M14 11v6M6 7l1 12.5A1.5 1.5 0 0 0 8.5 21h7a1.5 1.5 0 0 0 1.5-1.5L18 7M9 7V4.5A1.5 1.5 0 0 1 10.5 3h3A1.5 1.5 0 0 1 15 4.5V7"/></svg>' };
APP.icon = (k) => { const s = document.createElement('span'); s.className = 'ic ic-' + k; s.setAttribute('aria-hidden', 'true'); s.innerHTML = SVG[k] || ''; return s; };
APP.widthCtl = (idx, n, onChange) => h('button', { type: 'button', class: 'sm', title: '너비 조정', onclick: () => onChange((idx + 1) % n) }, '↔ ' + (['좁게', '보통', '넓게', '기본'][idx] || '기본'));

/* ---------- 팝업 (학급 사이트 ui.js 와 같음) ---------- */
function el(tag, cls, text) { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }
function popup(kind, msg, def, opt) {
  opt = opt || {};
  return new Promise((resolve) => {
    const ov = el('div', 'overlay ui-pop'); ov.style.zIndex = 200;
    const m = el('div', 'modal');
    const lines = String(msg || '').split('\n');
    const title = opt.title || (lines.length > 1 && lines[0].length < 40 ? lines.shift() : (kind === 'alert' ? '알림' : '확인'));
    m.append(el('h3', null, title));
    const body = lines.join('\n').trim(); if (body) m.append(el('div', 'ui-msg', body));
    const row = el('div', 'row ui-btns');
    const done = (v) => { ov.remove(); document.removeEventListener('keydown', key, true); resolve(v); };
    const ok = el('button', opt.danger ? 'danger' : 'primary', opt.ok || '확인');
    ok.onclick = () => done(kind === 'confirm' ? true : undefined);
    if (kind !== 'alert') { const no = el('button', null, opt.cancel || '취소'); no.onclick = () => done(false); row.append(no); }
    row.append(ok); m.append(row);
    const key = (e) => { if (e.key === 'Escape') { e.preventDefault(); done(kind === 'confirm' ? false : undefined); } else if (e.key === 'Enter') { e.preventDefault(); ok.click(); } };
    document.addEventListener('keydown', key, true);
    ov.append(m); document.body.append(ov); setTimeout(() => ok.focus(), 0);
  });
}
window.uiConfirm = (msg, opt) => popup('confirm', msg, null, opt);
window.uiAlert = (msg, opt) => popup('alert', msg, null, opt);
window.uiTypeConfirm = (title, msg, word, okText) => new Promise((resolve) => {
  const ov = el('div', 'overlay ui-pop'); ov.style.zIndex = 200;
  const m = el('div', 'modal'); m.append(el('h3', null, title), el('div', 'ui-msg ui-warn', msg));
  m.append(el('div', 'ui-msg', `계속하려면 아래 칸에 "${word}"라고 입력하세요.`));
  const input = el('input'); input.type = 'text'; input.autocomplete = 'off'; input.placeholder = word; m.append(input);
  const row = el('div', 'row ui-btns'), no = el('button', null, '취소'), ok = el('button', 'danger', okText || word);
  ok.disabled = true; input.oninput = () => { ok.disabled = input.value.trim() !== word; };
  const done = (v) => { ov.remove(); resolve(v); };
  no.onclick = () => done(false); ok.onclick = () => { if (input.value.trim() === word) done(true); };
  input.onkeydown = (e) => { if (e.key === 'Enter') ok.click(); if (e.key === 'Escape') done(false); };
  row.append(no, ok); m.append(row); ov.append(m); document.body.append(ov); setTimeout(() => input.focus(), 0);
});

/* ---------- 학년 설정: 학년도 · 학급 · 교시 ---------- */
const CFG = { year: null, classNames: [], periods: [] };
APP.cfg = CFG;
APP.ready = (async () => {
  const g = await GP.loadGeneral();
  CFG.year = Number(g.year); CFG.classNames = g.classNames.slice();
  let t = []; try { t = (await GP.readList('list_time')).map((i) => i.value).filter(Boolean); } catch (e) { /* 기본 */ }
  CFG.periods = t.length ? t : [1, 2, 3, 4, 5, 6].map((n) => n + '교시');
})();
APP.clsName = (n) => CFG.classNames[n - 1] || `${n}반`;
APP.perName = (p) => CFG.periods[p - 1] || `${p}교시`;
/* 학교 학년도: 3~12월은 학년도 그해, 1~2월은 다음 해 */
APP.yearFor = (mo) => (mo >= 3 ? CFG.year : CFG.year + 1);

/* ---------- 학생 이름 가리기 / 보이기 ---------- */
// 이름 가리기: 두 글자 → 김*, 세 글자 → 김*수, 네 글자 이상 → 남**희 (첫 글자와 끝 글자만)
APP.mask = (name) => {
  const s = String(name || '').trim(); if (s.length <= 1) return s;
  if (s.length === 2) return s[0] + '*';
  return s[0] + '*'.repeat(s.length - 2) + s[s.length - 1];
};
const isMale = (g) => /^(남|남자|남성|m|male)$/i.test(String(g || '').trim()), isFemale = (g) => /^(여|여자|여성|f|female)$/i.test(String(g || '').trim());
const FULL = { map: null };   // 키(반×100+번호) → { name, gender }  (비밀번호를 넣은 뒤에만)
APP.unlocked = () => !!FULL.map;
APP.fullOf = (key) => (FULL.map ? FULL.map.get(Number(key)) || null : null);
async function loadRoster() {
  const rows = await GP.getCol('data_student');
  const m = new Map();
  rows.forEach((r) => {
    const c = Number(r.student_class), n = Number(r.student_num), nm = String(r.student_name || '').trim();
    if (!c || !n || !nm) return;
    m.set(c * 100 + n, { name: nm, gender: isMale(r.student_gender) ? '남' : isFemale(r.student_gender) ? '여' : '' });
  });
  FULL.map = m;
}
/* 반 학생 목록 (비밀번호를 넣었을 때만): [{ num: 키, name, gender }] */
APP.classRoster = (classes) => {
  if (!FULL.map) return [];
  const out = [];
  FULL.map.forEach((v, k) => { if (classes.includes(Math.floor(k / 100))) out.push({ num: k, name: v.name, gender: v.gender }); });
  return out.sort((a, b) => a.num - b.num);
};
/* 학생 키 → 화면 번호: 한 반 대회면 '7', 여러 반이면 '3반 7' */
APP.multi = false;
APP.numLabel = (k) => { k = Number(k); if (!(k >= 100)) return String(k); const c = Math.floor(k / 100), n = k % 100; return APP.multi ? `${APP.clsName(c)} ${n}` : String(n); };
/* 지금 화면의 학생 목록 (대회 코드가 APP.roster() 로 씀) */
let CUR = [];
APP.setRoster = (list, multi) => { CUR = list || []; APP.multi = !!multi; };
APP.roster = () => CUR;

/* 잠금 풀기: 페이지 접근 비밀번호(명렬표에 들어갈 때 쓰는 비밀번호). 관리자 비밀번호도 됨 */
APP.tryLogin = async (pw) => {
  let r = await GP.login('access', pw);
  if (!r || !r.success) { const r2 = await GP.login('admin', pw); if (r2 && r2.success) r = r2; }
  if (!r || !r.success) throw new Error((r && r.message) || '비밀번호가 일치하지 않습니다.');
  try { GP.invalidate('data_student'); } catch (e) { /* 무시 */ }
  await loadRoster();
  setFlag(Date.now());
  return true;
};
/* 한 번 비밀번호를 넣으면 이 창(탭)을 닫을 때까지 다른 메뉴에 다녀와도 다시 묻지 않음 (바깥 화면에 표시만 남김, 비밀번호는 저장 안 함) */
const top0 = (() => { try { return window.parent && window.parent !== window && window.parent.document ? window.parent : window; } catch (e) { return window; } })();
function setFlag(v) { try { top0.__gpContestOk = v; } catch (e) { /* 무시 */ } }
APP.lock = async () => { FULL.map = null; setFlag(0); try { await GP.logout(); } catch (e) { /* 무시 */ } };
APP.checkUnlocked = async () => {   // 이미 로그인돼 있거나(같은 창에서 명렬표를 열었던 경우 등) 이 창에서 비밀번호를 넣은 적이 있으면 바로 풀림
  try {
    let ok = GP.hasLevel && GP.hasLevel('access');
    if (!ok && top0.__gpContestOk && !(await GP.secured())) ok = true;   // 보안 전환 전: 명렬표를 읽을 수 있으니 표시만 확인
    if (ok) { await loadRoster(); return true; }
  } catch (e) { FULL.map = null; }
  return false;
};
/* 고치기 전 확인: 잠겨 있으면 비밀번호를 한 번 묻고(동시에 여러 번 묻지 않음), 풀려 있으면 그냥 통과 */
let asking = null;
APP.ensureEdit = (why) => {
  if (FULL.map) return Promise.resolve(true);
  if (!asking) asking = APP.pwAsk('비밀번호 확인', (why || '대회를 만들거나 고치려면') + ' 명렬표에 들어갈 때 쓰는 페이지 비밀번호를 넣어 주세요.\n한 번 넣으면 이 창을 닫을 때까지 다시 묻지 않아요. (보기만 할 때는 필요 없어요)')
    .then((ok) => { asking = null; if (ok) { if (APP.afterUnlock) APP.afterUnlock(); APP.onUnlock.forEach((f) => { try { f(); } catch (e) { console.warn(e); } }); } return ok; });
  return asking;
};
APP.onUnlock = [];
/* 비밀번호 묻기 창 (기록 모드·잠금 풀기 공통) */
APP.pwAsk = (title, desc) => new Promise((resolve) => {
  const input = h('input', { type: 'password', placeholder: '비밀번호', autocomplete: 'off' }), err = h('div', { class: 'err' });
  const done = (v) => { ov.remove(); resolve(v); };
  const go = async () => {
    btn.disabled = true; err.textContent = '';
    try { await APP.tryLogin(input.value); done(true); } catch (e) { err.textContent = e.message || String(e); btn.disabled = false; input.select(); }
  };
  const btn = h('button', { class: 'primary', onclick: go }, '확인');
  input.addEventListener('keydown', (e) => { if (e.key === 'Enter') go(); if (e.key === 'Escape') done(false); });
  const ov = h('div', { class: 'overlay', style: 'z-index:120' }, h('div', { class: 'modal' }, h('h3', null, title), h('div', { class: 'muted', style: 'white-space:pre-line' }, desc), input, err, h('div', { class: 'row' }, h('button', { onclick: () => done(false) }, '취소'), btn)));
  document.body.append(ov); input.focus();
});
APP.api = async (what, o) => { if (what === 'unlock') return APP.tryLogin(o.pw); throw new Error('지원하지 않음'); };

/* ---------- 저장 (kv) ---------- */
const COL = 'data_contest';
const docId = (key) => (key === 'contest:index' ? 'index_' + CFG.year : key.startsWith('contest:c:') ? 'c_' + key.slice(10) : null);
APP.kvGet = async (keys) => {
  await APP.ready;
  const out = {};
  await Promise.all(keys.map(async (k) => {
    const id = docId(k); if (!id) return;
    const snap = await GP.db.collection(COL).doc(id).get();
    if (snap.exists) { try { out[k] = JSON.parse(snap.data().json || 'null'); } catch (e) { /* 깨진 자료 */ } }
  }));
  return out;
};
const NOPW = '비밀번호를 넣지 않아 저장하지 않았어요';
APP.kvSet = async (key, val) => {
  await APP.ready;
  const id = docId(key); if (!id) return;
  if (!FULL.map) { if (key === 'contest:index') return; if (!(await APP.ensureEdit('저장하려면'))) throw new Error(NOPW); }   // 보기 모드에서는 저장 안 함
  const v = Object.assign({}, val), rows = v._rows; delete v._rows;
  const json = JSON.stringify(v);
  if (json.length > 900000) throw new Error('TOOBIG');
  const data = { json, year: CFG.year };
  if (rows) data.rows = JSON.stringify(rows);   // 시간표(반별·월간·강좌별)에 올릴 경기 일정
  await GP.commit([{ type: 'set', col: COL, id, data }]);
};
APP.kvDel = async (key) => { await APP.ready; if (!FULL.map && !(await APP.ensureEdit('지우려면'))) throw new Error(NOPW); const id = docId(key); if (id) await GP.commit([{ type: 'delete', col: COL, id }]); };

/* ---------- 위쪽 학급 선택 (바깥 화면) ---------- */
APP.focusCls = () => { const s = window.__gpSel; return s && s.n ? Number(s.n) : null; };
APP.onFocus = [];
window.__gpClassChanged = (sel) => { APP.onFocus.forEach((f) => { try { f(sel); } catch (e) { console.warn(e); } }); };
})();

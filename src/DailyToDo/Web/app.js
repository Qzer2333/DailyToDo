'use strict';
/* ============ DailyToDo web UI ============ */
const $ = id => document.getElementById(id);
let S = null;                       // snapshot from C#
let now = new Date();
const V = {                         // local view state
  nav: 'panel', level: 'day', year: 0, month: 0, block: 0,
  unit: 'day', endOffset: 0, mode: 'all',
  cat: 'general', popType: 'daily', editingId: null
};

/* ---------- bridge ---------- */
function post(obj) { try { window.chrome.webview.postMessage(JSON.stringify(obj)); } catch (e) {} }
window.chrome.webview.addEventListener('message', e => {
  const m = e.data || {};
  if (m.type === 'state') {
    S = m; now = new Date(m.now);
    if (!V.year) { V.year = +m.effectiveToday.slice(0, 4); V.month = +m.effectiveToday.slice(5, 7); V.block = Math.floor(V.year / 12) * 12; }
    applyTheme(); renderAll();
  }
});
post({ type: 'ready' });

/* ---------- helpers ---------- */
const pad = n => String(n).padStart(2, '0');
const dkey = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const parseKey = k => { const p = k.split('-').map(Number); return new Date(p[0], p[1] - 1, p[2]); };
const effToday = () => S ? parseKey(S.effectiveToday) : new Date();
const todayK = () => S ? S.effectiveToday : dkey(new Date());
const recMap = () => new Map((S.dayRecords || []).map(r => [r.Date, r]));

function fmtDur(ms) {
  const s = Math.max(0, Math.floor(ms / 1000));
  const d = Math.floor(s / 86400), h = Math.floor((s % 86400) / 3600), m = Math.floor((s % 3600) / 60), sec = s % 60;
  if (d >= 1) return `${d}天 ${h}小时${m}分`;
  if (h >= 1) return `${h}小时${m}分`;
  return `${m}分${sec}秒`;
}
function statusText(t) {
  if (t.CompletedAt) return '已完成';
  const n = now.getTime();
  if (t.Type === 'Timed') {
    if (!t.DueAt) return '';
    const r = new Date(t.DueAt).getTime() - n;
    return r < 0 ? '已逾期' : '剩余 ' + fmtDur(r);
  }
  if (t.Type === 'Scheduled') {
    const st = new Date(t.StartAt).getTime();
    const en = st + (t.DurationMinutes || 0) * 60000;
    if (n < st) return `${String(t.StartAt).slice(11, 16)} 开始`;
    const r = en - n;
    return r < 0 ? '已逾期' : '剩余 ' + fmtDur(r);
  }
  return '每日任务';
}
function isOverdue(t) {
  if (t.CompletedAt) return false;
  const n = now.getTime();
  if (t.Type === 'Timed') return t.DueAt && n > new Date(t.DueAt).getTime();
  if (t.Type === 'Scheduled') return t.StartAt && n > (new Date(t.StartAt).getTime() + (t.DurationMinutes || 0) * 60000);
  return false;
}
function inTodayList(t, today) {
  if (t.Type === 'Daily' || t.Type === 'Timed') return true;
  const st = new Date(t.StartAt);
  const visible = st.getTime() - (t.ShowAheadMinutes || 0) * 60000;
  const v = new Date(visible);
  return dkey(v) <= dkey(today);
}
function calcStreak() {
  const recs = recMap();
  let d = new Date(effToday()); let n = 0;
  if (!recs.get(dkey(d))?.SignedIn) d.setDate(d.getDate() - 1);
  while (recs.get(dkey(d))?.SignedIn) { n++; d.setDate(d.getDate() - 1); }
  return n;
}
function applyTheme() {
  document.documentElement.dataset.theme = (S && S.settings && S.settings.Theme === 'Dark') ? 'dark' : 'light';
}

/* ---------- top-level render ---------- */
function renderAll() {
  renderTopbar();
  renderCalendar();
  renderChart();
  renderTasks();
  renderSettings();
}
const QUOTES = [
  { text: '千里之行，始于足下', author: '老子' },
  { text: '不积跬步，无以至千里', author: '荀子' },
  { text: '水滴石穿，绳锯木断', author: '班固' },
  { text: '锲而不舍，金石可镂', author: '荀子' },
  { text: '日拱一卒，功不唐捐', author: '胡适' },
  { text: '路虽远，行则将至', author: '《荀子》' },
  { text: '少壮不努力，老大徒伤悲', author: '汉乐府' },
  { text: '宝剑锋从磨砺出，梅花香自苦寒来', author: '《警世贤文》' },
  { text: '知不足而奋进，望远山而前行', author: '佚名' },
  { text: '今日事，今日毕', author: '谚语' },
  { text: '一分耕耘，一分收获', author: '谚语' },
  { text: '积土成山，风雨兴焉', author: '《荀子》' },
  { text: '行百里者半九十', author: '《战国策》' },
  { text: '慎终如始，则无败事', author: '《老子》' }
];
function dailyQuote(date) {
  const k = dkey(date);
  let h = 0;
  for (let i = 0; i < k.length; i++) h = (h * 31 + k.charCodeAt(i)) >>> 0;
  return QUOTES[h % QUOTES.length];
}
function renderTopbar() {
  $('streakNum').textContent = calcStreak();
  const t = S.today;
  const badge = $('todayBadge');
  badge.textContent = t.signedIn ? '今日已签到' : '今日未签到';
  badge.className = 'today-badge ' + (t.signedIn ? 'on' : 'off');

  const q = dailyQuote(effToday());
  const el = $('dailyQuote');
  if (el.textContent !== q.text) {
    el.textContent = q.text;
    el.title = q.author ? `—— ${q.author}` : '';
    el.classList.remove('quote-pop');
    void el.offsetWidth; // restart animation
    el.classList.add('quote-pop');
  }
}

/* ============ calendar ============ */
function renderCalendar() {
  const grid = $('calGrid');
  const title = $('calTitle');
  const today = effToday();
  const tk = todayK();
  grid.classList.toggle('picker', V.level !== 'day');
  grid.innerHTML = '';
  title.textContent = V.level === 'day' ? `${V.year}年${V.month}月`
    : V.level === 'month' ? `${V.year}年`
    : `${V.block} - ${V.block + 11}`;

  if (V.level === 'day') {
    const first = new Date(V.year, V.month - 1, 1);
    const start = new Date(first); start.setDate(1 - ((first.getDay() + 6) % 7));
    const recs = recMap();
    for (let i = 0; i < 42; i++) {
      const d = new Date(start); d.setDate(start.getDate() + i);
      const k = dkey(d);
      const rec = recs.get(k);
      const cls = ['day'];
      if (d.getMonth() !== V.month - 1) cls.push('dim');
      if (k < tk) cls.push(rec && rec.SignedIn ? 'signed' : 'missed');
      else if (k > tk) cls.push('future');
      else { cls.push('today'); if (rec && rec.SignedIn) cls.push('signed-today'); }
      const cell = document.createElement('div');
      cell.className = cls.join(' ');
      cell.dataset.date = k;
      cell.innerHTML = `<span class="num">${d.getDate()}</span>`;
      cell.addEventListener('mouseenter', () => showTooltip(k, cell));
      cell.addEventListener('mouseleave', () => $('calTooltip').classList.add('hidden'));
      grid.appendChild(cell);
    }
  } else if (V.level === 'month') {
    for (let m = 1; m <= 12; m++) {
      const cell = document.createElement('div');
      cell.className = 'picker-cell' + (m === V.month && V.year === today.getFullYear() ? ' current' : '');
      cell.textContent = m + '月';
      cell.addEventListener('click', () => { V.month = m; V.level = 'day'; renderCalendar(); });
      grid.appendChild(cell);
    }
  } else {
    for (let y = V.block; y < V.block + 12; y++) {
      const cell = document.createElement('div');
      cell.className = 'picker-cell' + (y === today.getFullYear() ? ' current' : '');
      cell.textContent = y;
      cell.addEventListener('click', () => { V.year = y; V.level = 'month'; renderCalendar(); });
      grid.appendChild(cell);
    }
  }
}

function showTooltip(k, cell) {
  const tip = $('calTooltip');
  const rec = recMap().get(k);
  const d = parseKey(k);
  let lines = `<div class="tt-title">${d.getMonth() + 1}月${d.getDate()}日</div>`;
  if (!rec) { lines += '<span class="tt-no">无记录</span>'; }
  else {
    lines += rec.SignedIn ? '<span class="tt-ok">已签到 ✓</span>' : '<span class="tt-no">未签到</span>';
    if (rec.DailyTasks && rec.DailyTasks.length) {
      lines += `<div>每日 ${rec.DailyCompleted}/${rec.DailyTasks.length}</div>`;
      for (const t of rec.DailyTasks) lines += `<div class="${t.Completed ? 'tt-ok' : 'tt-no'}">${t.Completed ? '✔' : '✘'} ${t.Title}</div>`;
    }
    const parts = [];
    if (rec.TimedCompleted) parts.push(`限时 ${rec.TimedCompleted}`);
    if (rec.ScheduledCompleted) parts.push(`预定 ${rec.ScheduledCompleted}`);
    if (rec.OverdueCompletedCount) parts.push(`逾期补勾 ${rec.OverdueCompletedCount}`);
    if (parts.length) lines += `<div>${parts.join(' · ')}</div>`;
  }
  tip.innerHTML = lines;
  tip.classList.remove('hidden');
  const r = cell.getBoundingClientRect();
  tip.style.left = Math.min(r.left, innerWidth - 270) + 'px';
  tip.style.top = (r.bottom + 6) + 'px';
}

/* ============ chart ============ */
const UNIT_ORDER = ['day', 'week', 'month', 'year'];
const DAY0 = Date.UTC(2000, 0, 3); // Monday anchor
function dayIdx(y, m, d) { return Math.round((Date.UTC(y, m, d) - DAY0) / 86400000); }
function dateFromDayIdx(idx) { const d = new Date(2000, 0, 3); d.setDate(d.getDate() + idx); return d; }
function periodOf(d, unit) {
  const y = d.getFullYear(), m = d.getMonth(), dd = d.getDate();
  if (unit === 'day') return { idx: dayIdx(y, m, dd), start: new Date(y, m, dd), end: new Date(y, m, dd) };
  if (unit === 'week') {
    const idx = Math.floor(dayIdx(y, m, dd) / 7);
    const start = dateFromDayIdx(idx * 7);
    const end = dateFromDayIdx(idx * 7 + 6);
    return { idx, start, end };
  }
  if (unit === 'month') return { idx: y * 12 + m, start: new Date(y, m, 1), end: new Date(y, m + 1, 0) };
  return { idx: y, start: new Date(y, 0, 1), end: new Date(y, 11, 31) };
}
function periodFromIdx(idx, unit) {
  if (unit === 'day') return { idx, start: dateFromDayIdx(idx), end: dateFromDayIdx(idx) };
  if (unit === 'week') return { idx, start: dateFromDayIdx(idx * 7), end: dateFromDayIdx(idx * 7 + 6) };
  if (unit === 'month') { const y = Math.floor(idx / 12), m = idx % 12; return { idx, start: new Date(y, m, 1), end: new Date(y, m + 1, 0) }; }
  return { idx, start: new Date(idx, 0, 1), end: new Date(idx, 11, 31) };
}
function fmtRange(start, end, unit) {
  if (unit === 'day') return `${start.getMonth() + 1}/${start.getDate()}`;
  if (unit === 'week') return `${start.getMonth() + 1}/${start.getDate()} - ${end.getMonth() + 1}/${end.getDate()}`;
  if (unit === 'month') return `${start.getFullYear()}年${start.getMonth() + 1}月`;
  return `${start.getFullYear()}年`;
}
function fmtLabel(start, end, unit) {
  if (unit === 'day' || unit === 'week') return `${start.getMonth() + 1}/${start.getDate()}`;
  if (unit === 'month') return `${start.getMonth() + 1}月`;
  return `${start.getFullYear()}`;
}
function bucketValue(start, end, recs, mode) {
  let v = 0;
  const cur = new Date(start);
  while (cur <= end) {
    const r = recs.get(dkey(cur));
    if (r) v += mode === 'all' ? r.DailyCompleted + r.TimedCompleted + r.ScheduledCompleted : r.DailyCompleted;
    cur.setDate(cur.getDate() + 1);
  }
  return v;
}
function niceTicks(max) {
  if (max <= 0) return [0];
  const rough = max / 4;
  const mag = Math.pow(10, Math.floor(Math.log10(rough)));
  const norm = rough / mag;
  const step = Math.max(1, (norm < 1.5 ? 1 : norm < 3.5 ? 2 : norm < 7.5 ? 5 : 10) * mag);
  const ticks = [];
  for (let v = 0; v <= max; v += step) ticks.push(v);
  if (ticks[ticks.length - 1] < max) ticks.push(max);
  return ticks;
}
function renderChart() {
  const unit = V.unit;
  const today = effToday();
  const tb = periodOf(today, unit).idx;
  const endIdx = tb - V.endOffset;
  const startIdx = endIdx - 6; // always 7 bars
  const recs = recMap();
  const bars = [];
  let max = 0;
  for (let i = 0; i < 7; i++) {
    const p = periodFromIdx(startIdx + i, unit);
    const v = bucketValue(p.start, p.end, recs, V.mode);
    max = Math.max(max, v);
    bars.push({ v, p });
  }
  const ticks = niceTicks(max);
  const body = $('chartBody');
  body.innerHTML = `
    <div class="chart-grid">${ticks.map(t =>
      `<div class="grid-line" style="bottom:${max ? t / max * 100 : 0}%"><span class="num">${t}</span></div>`).join('')}
    </div>
    <div class="chart-bars">${bars.map(b => {
      const pct = b.v > 0 ? Math.max(2, b.v / Math.max(1, max) * 100) : 0.8;
      return `<div class="bar-wrap" title="${fmtRange(b.p.start, b.p.end, unit)}：完成 ${b.v} 项">
        <div class="bar-area"><div class="bar-val ${b.v ? '' : 'empty'}" style="height:${pct}%"></div></div>
        <div class="bar-label num">${fmtLabel(b.p.start, b.p.end, unit)}</div></div>`;
    }).join('')}</div>`;

  const total = bars.reduce((a, b) => a + b.v, 0);
  const unitName = { day: '天', week: '周', month: '月', year: '年' }[unit];
  $('chartSummary').textContent = `按${unitName} · 共 ${total} 项${V.mode === 'all' ? '（含限时/预定）' : '每日任务'}`;

  // slider: window in bucket units; track = earliest record .. today (min 14 buckets)
  const first = parseKey(S.earliestRecordDate || todayK());
  const eb = periodOf(first, unit).idx;
  const dataBuckets = Math.max(1, tb - eb + 1);
  const totalBuckets = Math.max(dataBuckets, 14);
  const eo = Math.max(0, Math.min(totalBuckets - 7, V.endOffset));
  V.endOffset = eo;
  const winStart = totalBuckets - 7 - eo;
  const w = $('chartWindow');
  w.style.left = (winStart / totalBuckets * 100) + '%';
  w.style.width = Math.max(4, 7 / totalBuckets * 100) + '%';
}

function cycleUnit(delta) {
  const i = UNIT_ORDER.indexOf(V.unit);
  const j = Math.max(0, Math.min(UNIT_ORDER.length - 1, i + (delta > 0 ? 1 : -1)));
  if (j === i) return;
  V.unit = UNIT_ORDER[j];
  V.endOffset = 0;
  renderChart();
}/* drag reorder insertion indicator */
let dropState = null;
const dropLine = document.createElement('div');
dropLine.className = 'drop-line';
function computeBeforeId(state, fallbackId) {
  if (!state || state.type === 'end' || !state.targetId) return null;
  const rows = Array.from(document.querySelectorAll('.task-row'));
  const idx = rows.findIndex(r => r.dataset.id === state.targetId);
  if (state.type === 'before') return state.targetId;
  return (idx >= 0 && idx + 1 < rows.length) ? rows[idx + 1].dataset.id : null;
}
function updateDropLine() {
  const list = $('tasksList');
  if (!dropState || !list) { dropLine.classList.remove('show'); if (dropLine.parentNode) dropLine.remove(); return; }
  if (!dropLine.parentNode) list.appendChild(dropLine);
  const listRect = list.getBoundingClientRect();
  let top;
  if (dropState.type === 'end') {
    top = list.scrollHeight - 1;
  } else {
    const row = list.querySelector(`.task-row[data-id="${dropState.targetId}"]`);
    if (!row) { dropLine.classList.remove('show'); return; }
    const r = row.getBoundingClientRect();
    top = (dropState.type === 'before' ? r.top : r.bottom) - listRect.top;
  }
  dropLine.style.top = Math.max(0, top) + 'px';
  dropLine.classList.add('show');
}

/* ============ tasks ============ */
function renderTasks() {
  const today = effToday();
  const list = (S.tasks || []).filter(t => inTodayList(t, today));
  const ordered = [...list.filter(t => !t.CompletedAt).sort((a, b) => a.SortOrder - b.SortOrder),
    ...list.filter(t => t.CompletedAt).sort((a, b) => a.CompletedAt.localeCompare(b.CompletedAt))];
  const box = $('tasksList');
  box.innerHTML = '';
  if (!ordered.length) {
    box.innerHTML = `<div class="empty"><div class="big">＋</div><div>还没有任务，点右上角添加</div></div>`;
    $('tasksProgress').textContent = `${S.today.dailyCompleted}/${S.today.dailyTotal}`;
    return;
  }
  for (const t of ordered) box.appendChild(taskRow(t));
  $('tasksProgress').textContent = `${S.today.dailyCompleted}/${S.today.dailyTotal}`;
}

const ICON_EDIT = `<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M10.8 3.2l2 2L5.4 12.6l-2.9.9.9-2.9z"/><path d="M9.5 4.5l2 2"/></svg>`;
const ICON_TRASH = `<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M3 3.5h10"/><path d="M4.6 3.5v8.1a1.4 1.4 0 0 0 1.4 1.4h4a1.4 1.4 0 0 0 1.4-1.4V3.5"/><path d="M6.3 3.5V2.3h3.4v1.2"/><path d="M6.7 6.3v4.1"/><path d="M9.3 6.3v4.1"/></svg>`;

let deletePending = null;
function openDeleteModal(t) {
  deletePending = t.Id;
  $('delText').textContent = `删除「${t.Title}」？`;
  $('delMask').classList.remove('hidden');
}
function closeDeleteModal() {
  $('delMask').classList.add('hidden');
  deletePending = null;
}

function taskRow(t) {
  const row = document.createElement('div');
  row.className = 'task-row' + (t.CompletedAt ? ' done' : '');
  row.dataset.id = t.Id;
  const overdue = isOverdue(t);
  row.innerHTML = `
    <span class="drag-handle${t.CompletedAt ? ' hidden' : ''}">≡</span>
    <div class="task-main">
      <span class="badge ${t.Type === 'Daily' ? 'daily' : t.Type === 'Timed' ? 'timed' : 'scheduled'}">${t.Type === 'Daily' ? '每日' : t.Type === 'Timed' ? '限时' : '预定'}</span>
      <span class="task-title">${esc(t.Title)}</span>
      <span class="task-status num ${overdue ? 'overdue' : ''}">${statusText(t)}</span>
    </div>
    <div class="task-actions">
      <input type="checkbox" class="task-check" ${t.CompletedAt ? 'checked' : ''}/>
      <button class="icon-btn" title="编辑">${ICON_EDIT}</button>
      <button class="icon-btn del" title="删除">${ICON_TRASH}</button>
    </div>`;
  const cb = row.querySelector('.task-check');
  cb.addEventListener('change', () => toggleTask(t, cb.checked));
  row.querySelectorAll('.icon-btn')[0].addEventListener('click', () => openPopover(t));
  row.querySelectorAll('.icon-btn')[1].addEventListener('click', () => openDeleteModal(t));
  if (!t.CompletedAt) {
    row.draggable = true;
    row.addEventListener('dragstart', e => { e.dataTransfer.setData('text/plain', t.Id); e.dataTransfer.effectAllowed = 'move'; });
    row.addEventListener('dragover', e => {
      e.preventDefault();
      if (e.dataTransfer) e.dataTransfer.dropEffect = 'move';
      const r = row.getBoundingClientRect();
      const half = (e.clientY - r.top) < r.height / 2;
      dropState = { type: half ? 'before' : 'after', targetId: t.Id };
      updateDropLine();
    });
    row.addEventListener('drop', e => {
      e.preventDefault();
      const id = e.dataTransfer.getData('text/plain');
      if (id && id !== t.Id) post({ type: 'moveTask', id, beforeId: computeBeforeId(dropState, t.Id) });
      dropState = null; updateDropLine();
    });
    row.addEventListener('dragend', () => { dropState = null; updateDropLine(); });
  }
  return row;
}

function toggleTask(t, checked) {
  if (checked) {
    const row = $('tasksList').querySelector(`.task-row[data-id="${t.Id}"]`);
    if (row) {
      row.classList.add('completing');
      setTimeout(() => post({ type: 'toggleTask', id: t.Id, completed: true }), 480);
      return;
    }
  }
  post({ type: 'toggleTask', id: t.Id, completed: checked });
}

/* ---------- add / edit popover ---------- */
function openPopover(task) {
  V.editingId = task ? task.Id : null;
  V.popType = task ? (task.Type === 'Timed' ? 'timed' : task.Type === 'Scheduled' ? 'scheduled' : 'daily') : 'daily';
  $('popTitle').value = task ? task.Title : '';
  const tabs = document.querySelectorAll('.pop-type-btn');
  tabs.forEach(b => b.classList.toggle('active', b.dataset.type === V.popType));
  renderPopFields(task);
  $('popError').classList.add('hidden');
  $('taskPopover').classList.remove('hidden');
  $('popTitle').focus();
}
function renderPopFields(task) {
  const p = V.popType;
  let h = '';
  if (p === 'timed') {
    h = `<div class="row"><label>截止</label><input type="date" id="pfDueDate"/><input type="time" id="pfDueTime" value="18:00"/></div>`;
  } else if (p === 'scheduled') {
    h = `<div class="row"><label>开始</label><input type="date" id="pfStartDate"/><input type="time" id="pfStartTime" value="09:00"/></div>
         <div class="row"><label>时长(分)</label><input type="number" id="pfDur" min="1" value="60"/></div>
         <label class="pop-check"><input type="checkbox" id="pfAhead"/>提前 <input type="number" id="pfAheadMin" min="0" value="30" style="width:54px" disabled/> 分钟</label>`;
  }
  $('popFields').innerHTML = h;
  const d = new Date(now);
  if (p === 'timed') {
    $('pfDueDate').value = dkey(d);
    if (task && task.DueAt) { $('pfDueDate').value = String(task.DueAt).slice(0, 10); $('pfDueTime').value = String(task.DueAt).slice(11, 16); }
  } else if (p === 'scheduled') {
    $('pfStartDate').value = dkey(d);
    if (task && task.StartAt) {
      $('pfStartDate').value = String(task.StartAt).slice(0, 10);
      $('pfStartTime').value = String(task.StartAt).slice(11, 16);
      $('pfDur').value = task.DurationMinutes || 60;
      const ahead = task.ShowAheadMinutes || 0;
      $('pfAhead').checked = ahead > 0;
      $('pfAheadMin').value = ahead;
      $('pfAheadMin').disabled = !(ahead > 0);
    }
    $('pfAhead').addEventListener('change', () => { $('pfAheadMin').disabled = !$('pfAhead').checked; });
  }
}
function closePopover() { $('taskPopover').classList.add('hidden'); V.editingId = null; }
function savePopover() {
  const title = $('popTitle').value.trim();
  if (!title) { showPopError('请输入任务标题'); return; }
  const msg = { type: V.editingId ? 'updateTask' : 'addTask', id: V.editingId, title, taskType: V.popType };
  if (V.popType === 'timed') {
    const dv = $('pfDueDate').value, tv = $('pfDueTime').value;
    if (!dv || !tv) { showPopError('请填写截止时间'); return; }
    msg.dueAt = dv + 'T' + tv + ':00';
  } else if (V.popType === 'scheduled') {
    const sv = $('pfStartDate').value, stv = $('pfStartTime').value;
    const dur = parseInt($('pfDur').value, 10);
    const ahead = $('pfAhead').checked ? parseInt($('pfAheadMin').value, 10) : 0;
    if (!sv || !stv) { showPopError('请填写开始时间'); return; }
    if (!dur || dur <= 0) { showPopError('时长需为正整数（分钟）'); return; }
    if (isNaN(ahead) || ahead < 0) { showPopError('提前分钟数无效'); return; }
    msg.startAt = sv + 'T' + stv + ':00';
    msg.durationMinutes = dur;
    msg.showAheadMinutes = ahead;
  }
  post(msg);
  closePopover();
}
function showPopError(t) { const e = $('popError'); e.textContent = t; e.classList.remove('hidden'); }

/* ============ settings ============ */
function renderSettings() {
  const s = S.settings;
  const el = $('settingsContent');
  const resetTimes = [];
  for (let h = 0; h < 24; h++) { resetTimes.push(`${pad(h)}:00`, `${pad(h)}:30`); }
  const curReset = String(s.DailyResetTime).slice(0, 5);
  let h = '';
  if (V.cat === 'general') {
    h = `<div class="set-panel"><h3>通用</h3>
      <div class="set-row"><div><div class="label">每日重置时刻</div><div class="hint">每日任务在该时刻刷新为未完成</div></div>
        <select id="setReset">${resetTimes.map(t => `<option ${t === curReset ? 'selected' : ''}>${t}</option>`).join('')}</select></div>
      <div class="set-row"><div class="label">开机自动启动</div>
        <label class="check"><input type="checkbox" id="setAuto" ${s.AutoStart ? 'checked' : ''}/></label></div></div>`;
  } else if (V.cat === 'notify') {
    h = `<div class="set-panel"><h3>通知</h3>
      <div class="set-row"><div><div class="label">到点 / 临期系统通知</div></div>
        <label class="check"><input type="checkbox" id="setNotif" ${s.NotificationsEnabled ? 'checked' : ''}/></label></div>
      <div class="set-row"><div><div class="label">提前提醒</div><div class="hint">限时/预定任务临近截止时提前通知</div></div>
        <select id="setLead">${[5, 10, 15, 30, 60].map(m => `<option ${m === s.NotificationLeadMinutes ? 'selected' : ''}>${m}</option>`).join('')}</select></div></div>`;
  } else if (V.cat === 'appearance') {
    h = `<div class="set-panel"><h3>外观</h3>
      <div class="set-row"><div class="label">主题</div>
        <div style="display:flex;gap:8px">
          <button class="btn ${s.Theme !== 'Dark' ? 'primary' : ''}" id="setLight">浅色</button>
          <button class="btn ${s.Theme === 'Dark' ? 'primary' : ''}" id="setDark">深色</button>
        </div></div></div>`;
  } else {
    h = `<div class="set-panel"><h3>数据</h3>
      <div class="set-row"><div><div class="label">数据文件</div><div class="hint">单文件 JSON，可手动备份</div></div></div>
      <div class="data-path">${esc(S.dataFilePath || '')}</div>
      <div style="margin-top:14px"><button class="btn" id="setOpenFolder">打开数据文件夹</button></div></div>`;
  }
  el.innerHTML = h;
  const wire = (id, fn) => { const n = $(id); if (n) n.addEventListener('change', fn); };
  if (V.cat === 'general') {
    wire('setReset', e => post({ type: 'setSettings', dailyResetTime: e.target.value }));
    wire('setAuto', e => post({ type: 'setSettings', autoStart: e.target.checked }));
  } else if (V.cat === 'notify') {
    wire('setNotif', e => post({ type: 'setSettings', notificationsEnabled: e.target.checked }));
    wire('setLead', e => post({ type: 'setSettings', notificationLeadMinutes: +e.target.value }));
  } else if (V.cat === 'appearance') {
    $('setLight').addEventListener('click', () => post({ type: 'setSettings', theme: 'Light' }));
    $('setDark').addEventListener('click', () => post({ type: 'setSettings', theme: 'Dark' }));
  } else {
    $('setOpenFolder').addEventListener('click', () => post({ type: 'openDataFolder' }));
  }
}

/* ---------- events ---------- */
document.querySelectorAll('.nav-btn').forEach(b => b.addEventListener('click', () => {
  V.nav = b.dataset.view;
  document.querySelectorAll('.nav-btn').forEach(x => x.classList.toggle('active', x === b));
  const panel = $('panelView'), settings = $('settingsView');
  const showPanel = V.nav === 'panel';
  panel.classList.toggle('hidden', !showPanel);
  settings.classList.toggle('hidden', showPanel);
  const next = showPanel ? panel : settings;
  next.classList.remove('view-enter');
  void next.offsetWidth; // restart animation
  next.classList.add('view-enter');
  closePopover();
}));

// calendar controls
$('calPrev').addEventListener('click', () => { V.step(-1); });
$('calNext').addEventListener('click', () => { V.step(1); });
V.step = function (d) {
  if (V.level === 'day') {
    V.month += d;
    if (V.month < 1) { V.month = 12; V.year--; }
    if (V.month > 12) { V.month = 1; V.year++; }
  } else if (V.level === 'month') { V.year += d; }
  else { V.block += d * 12; }
  renderCalendar();
};
$('calTitle').addEventListener('click', () => {
  V.level = V.level === 'day' ? 'month' : V.level === 'month' ? 'year' : 'day';
  renderCalendar();
});
$('calToday').addEventListener('click', () => {
  const t = effToday();
  V.year = t.getFullYear(); V.month = t.getMonth() + 1; V.level = 'day'; V.block = Math.floor(V.year / 12) * 12;
  renderCalendar();
});
$('jumpInput').addEventListener('keydown', e => {
  if (e.key !== 'Enter') return;
  const s = e.target.value.trim();
  const m = s.match(/^(\d{4})[-/](\d{1,2})(?:[-/](\d{1,2}))?$/);
  if (m) {
    V.year = +m[1]; V.month = Math.min(12, Math.max(1, +m[2])); V.level = 'day';
    renderCalendar(); e.target.value = '';
  }
});
document.querySelector('.cal-card').addEventListener('wheel', e => {
  e.preventDefault();
  V.step(e.deltaY > 0 ? 1 : -1);
}, { passive: false });

// chart controls
document.querySelectorAll('.capsule-btn').forEach(b => b.addEventListener('click', () => {
  V.mode = b.dataset.mode;
  document.querySelectorAll('.capsule-btn').forEach(x => x.classList.toggle('active', x === b));
  $('capsuleThumb').style.transform = V.mode === 'all' ? 'translateX(0)' : 'translateX(102px)';
  renderChart();
}));
document.querySelector('.chart-card').addEventListener('wheel', e => {
  e.preventDefault();
  cycleUnit(e.deltaY < 0 ? 1 : -1);   // wheel up = coarser unit (week/month/year)
}, { passive: false });

// slider pan
(function () {
  const track = $('chartTrackCapsule');
  const win = $('chartWindow');
  let dragging = false;
  function setFromX(clientX) {
    const r = track.getBoundingClientRect();
    const unit = V.unit;
    const today = effToday();
    const tb = periodOf(today, unit).idx;
    const first = parseKey(S.earliestRecordDate || todayK());
    const eb = periodOf(first, unit).idx;
    const dataBuckets = Math.max(1, tb - eb + 1);
    const totalBuckets = Math.max(dataBuckets, 14);
    const pct = Math.max(0, Math.min(1, (clientX - r.left) / r.width));
    const winStart = Math.round(pct * (totalBuckets - 7));
    V.endOffset = Math.max(0, Math.min(totalBuckets - 7, totalBuckets - 7 - winStart));
    renderChart();
  }
  win.addEventListener('pointerdown', e => { dragging = true; win.setPointerCapture(e.pointerId); e.preventDefault(); });
  win.addEventListener('pointermove', e => { if (dragging) setFromX(e.clientX); });
  win.addEventListener('pointerup', e => { dragging = false; });
  track.addEventListener('click', e => { if (e.target === track) setFromX(e.clientX); });
})();

// tasks
$('addBtn').addEventListener('click', () => {
  const pop = $('taskPopover');
  if (!pop.classList.contains('hidden')) { closePopover(); return; }
  openPopover(null);
});
document.addEventListener('pointerdown', e => {
  const pop = $('taskPopover');
  if (pop.classList.contains('hidden')) return;
  if (pop.contains(e.target) || e.target === $('addBtn') || $('addBtn').contains(e.target)) return;
  closePopover();
});
document.addEventListener('keydown', e => {
  if (e.key !== 'Escape') return;
  if (!$('delMask').classList.contains('hidden')) closeDeleteModal();
  else closePopover();
});
$('delCancel').addEventListener('click', closeDeleteModal);
$('delConfirm').addEventListener('click', () => {
  if (deletePending) post({ type: 'deleteTask', id: deletePending });
  closeDeleteModal();
});
$('delMask').addEventListener('pointerdown', e => { if (e.target === $('delMask')) closeDeleteModal(); });
document.querySelectorAll('.pop-type-btn').forEach(b => b.addEventListener('click', () => {
  V.popType = b.dataset.type;
  document.querySelectorAll('.pop-type-btn').forEach(x => x.classList.toggle('active', x === b));
  renderPopFields(null);
}));
$('popCancel').addEventListener('click', closePopover);
$('popSave').addEventListener('click', savePopover);
$('popTitle').addEventListener('keydown', e => { if (e.key === 'Enter') savePopover(); });
$('tasksList').addEventListener('drop', e => {
  e.preventDefault();
  const id = e.dataTransfer.getData('text/plain');
  if (id) post({ type: 'moveTask', id, beforeId: computeBeforeId(dropState, null) });
  dropState = null; updateDropLine();
});
$('tasksList').addEventListener('dragover', e => {
  e.preventDefault();
  if (!e.target.closest('.task-row')) { dropState = { type: 'end', targetId: null }; updateDropLine(); }
});
$('tasksList').addEventListener('dragleave', e => {
  if (!e.relatedTarget || !$('tasksList').contains(e.relatedTarget)) { dropState = null; updateDropLine(); }
});

// settings
document.querySelectorAll('.cat-btn').forEach(b => b.addEventListener('click', () => {
  V.cat = b.dataset.cat;
  document.querySelectorAll('.cat-btn').forEach(x => x.classList.toggle('active', x === b));
  renderSettings();
  $('settingsContent').scrollTop = 0;
}));
const cats = ['general', 'notify', 'appearance', 'data'];
let catLock = 0;
$('settingsContent').addEventListener('wheel', e => {
  const el = e.currentTarget;
  const atBottom = el.scrollTop + el.clientHeight >= el.scrollHeight - 2;
  const atTop = el.scrollTop <= 2;
  const nowT = Date.now();
  if (nowT - catLock < 350) return;
  if (e.deltaY > 0 && atBottom) {
    catLock = nowT;
    const i = cats.indexOf(V.cat);
    if (i < cats.length - 1) {
      V.cat = cats[i + 1];
      document.querySelectorAll('.cat-btn').forEach(x => x.classList.toggle('active', x.dataset.cat === V.cat));
      renderSettings(); el.scrollTop = 0;
    }
  } else if (e.deltaY < 0 && atTop) {
    catLock = nowT;
    const i = cats.indexOf(V.cat);
    if (i > 0) {
      V.cat = cats[i - 1];
      document.querySelectorAll('.cat-btn').forEach(x => x.classList.toggle('active', x.dataset.cat === V.cat));
      renderSettings(); el.scrollTop = el.scrollHeight;
    }
  }
});

/* ---------- live countdown ---------- */
setInterval(() => {
  now = new Date();
  document.querySelectorAll('.task-row').forEach(row => {
    const id = row.dataset.id;
    const t = (S.tasks || []).find(x => x.Id === id);
    if (!t) return;
    const st = row.querySelector('.task-status');
    if (st && !t.CompletedAt) {
      st.textContent = statusText(t);
      st.classList.toggle('overdue', isOverdue(t));
    }
  });
}, 1000);

/* ---------- misc ---------- */
function esc(s) { return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); }













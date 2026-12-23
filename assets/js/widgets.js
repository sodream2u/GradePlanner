/*
 * widgets.js : 바탕화면 위젯(설치 없이 브라우저 창으로 띄우는 작은 창) 설정을 저장하고 창을 여는 공용 도구
 *   - 설정은 이 브라우저에 저장됩니다(localStorage 'gp_widgets'). 다른 브라우저·다른 컴퓨터와는 공유되지 않습니다.
 *   - 위젯 창은 index.html?w=<위젯ID>#/<페이지> 로 열리며, 메뉴줄 없이 그 페이지만 보여 줍니다.
 *   - 창을 옮기거나 크기를 바꾸면 위젯 창이 스스로 위치·크기를 저장해서, 다음에 열 때 같은 자리에 뜹니다.
 */
(function (root) {
  'use strict';
  var KEY = 'gp_widgets';
  var me = document.currentScript && document.currentScript.src;
  var BASE = me ? new URL('../../', me).href : new URL('./', location.href).href;   // 사이트 맨 위 주소 (assets/js/ 의 두 단계 위)

  // 위젯에 띄울 수 있는 페이지 (index.html 메뉴와 같은 이름)
  var PAGES = [
    ['home', '홈'], ['overview', '학년 개요'], ['namelist', '학년 전체 명렬표'],
    ['timetable-basic', '기초 시간표'], ['timetable-monthly', '월간 시간표 조회'], ['timetable-special', '전담 시간표'],
    ['timetable-room', '특별실 시간표'], ['lookup-class', '반별 일정'], ['lookup-course', '강좌별 시간표 조회'],
    ['budget', '예산'], ['mall-id', '쇼핑몰 학교 ID'], ['links', '바로가기'], ['classroom', '교실배치도'], ['extension', '내선번호']
  ];
  var labelOf = function (p) { for (var i = 0; i < PAGES.length; i++) if (PAGES[i][0] === p) return PAGES[i][1]; return p; };

  function list() {
    var a = []; try { a = JSON.parse(localStorage.getItem(KEY) || '[]') || []; } catch (e) { a = []; }
    return Array.isArray(a) ? a.filter(function (w) { return w && w.id && w.page; }) : [];
  }
  function save(a) { try { localStorage.setItem(KEY, JSON.stringify(a)); } catch (e) { /* 저장 공간 없음 */ } }
  function get(id) { return list().filter(function (w) { return w.id === id; })[0] || null; }
  function update(id, patch) {
    var a = list(), hit = false;
    a.forEach(function (w) { if (w.id === id) { for (var k in patch) w[k] = patch[k]; hit = true; } });
    if (hit) save(a); return hit;
  }
  function add(page) {
    var a = list(), n = a.length;
    var w = { id: Date.now().toString(36) + Math.random().toString(36).slice(2, 5), page: page || 'overview', w: 480, h: 640, x: 40 + n * 30, y: 40 + n * 30, zoom: 0.9, refresh: 30 };
    a.push(w); save(a); return w;
  }
  function remove(id) { save(list().filter(function (w) { return w.id !== id; })); }
  function urlOf(w) { return BASE + 'index.html?w=' + encodeURIComponent(w.id) + '#/' + w.page; }
  // 창 열기. 같은 위젯은 같은 이름의 창을 써서 두 번 눌러도 창이 하나만 생김. 팝업이 막히면 null.
  function open(w) {
    var f = 'popup=yes,width=' + Math.max(200, Math.round(w.w || 480)) + ',height=' + Math.max(150, Math.round(w.h || 640));
    if (w.x != null && w.y != null) f += ',left=' + Math.round(w.x) + ',top=' + Math.round(w.y);
    try { return window.open(urlOf(w), 'gpw_' + w.id, f); } catch (e) { return null; }
  }
  function openAll() {
    var r = { opened: 0, blocked: 0 };
    list().forEach(function (w) { if (open(w)) r.opened++; else r.blocked++; });
    return r;
  }
  root.GPW = { BASE: BASE, PAGES: PAGES, labelOf: labelOf, list: list, save: save, get: get, update: update, add: add, remove: remove, urlOf: urlOf, open: open, openAll: openAll, startUrl: BASE + 'widgets-start.html' };
})(window);

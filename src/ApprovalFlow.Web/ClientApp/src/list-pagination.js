export function newPageState() {
  return { page: 1, pageSize: 20, totalCount: 0 };
}

export function paginationMarkup({ page, pageSize, totalCount }, count) {
  const maxPage = Math.max(1, Math.ceil(totalCount / pageSize));
  const start = totalCount ? (page - 1) * pageSize + 1 : 0;
  return `<nav class="list-pagination" aria-label="清單分頁">
    <span>顯示 ${start}–${start ? start + count - 1 : 0} / ${totalCount} 筆</span>
    <div><label>每頁筆數 <select data-list-size aria-label="每頁筆數">${[20, 50, 100].map(size =>
      `<option value="${size}" ${size === pageSize ? 'selected' : ''}>${size} 筆</option>`).join('')}</select></label>
    <button class="button button-quiet" type="button" data-list-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}>上一頁</button>
    <span class="list-pagination-jump"><form data-list-jump><label>第 <input type="number" name="page" aria-label="前往頁碼" min="1" max="${maxPage}" step="1" required value="${page}"> / ${maxPage} 頁</label>
    <button class="button button-quiet" type="submit">前往</button></form>
    <button class="button button-quiet" type="button" data-list-page="${page + 1}" ${page >= maxPage ? 'disabled' : ''}>下一頁</button></span></div>
  </nav>`;
}

export function bindPagination(root, paging, reload) {
  const change = async page => {
    paging.page = page;
    if (await reload()) root.querySelector('.list-result-heading')?.focus({ preventScroll: true });
  };
  root.querySelectorAll('[data-list-page]').forEach(button => button.addEventListener('click', () => change(Number(button.dataset.listPage))));
  root.querySelector('[data-list-size]').addEventListener('change', event => {
    paging.pageSize = Number(event.target.value);
    change(1);
  });
  root.querySelector('[data-list-jump]').addEventListener('submit', event => {
    event.preventDefault();
    if (event.target.reportValidity()) change(Number(event.target.elements.page.value));
  });
}

// Work on a snapshot: callers decide whether the response still owns the current view.
export async function readListPage(api, path, paging, filters = {}, previewRows = null) {
  let page = paging.page;
  const pageSize = paging.pageSize;
  const params = new URLSearchParams({ pageSize });
  Object.entries(filters).forEach(([key, value]) => { if (value) params.set(key, value); });
  while (true) {
    params.set('page', page);
    const result = previewRows ? { totalCount: previewRows.length,
      items: previewRows.slice((page - 1) * pageSize, page * pageSize) } : await api(`${path}?${params}`);
    const last = Math.max(1, Math.ceil(result.totalCount / pageSize));
    if (page > last) { page = last; continue; }
    return { ...result, page, pageSize };
  }
}

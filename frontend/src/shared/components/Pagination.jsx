export function Pagination({ page, pageSize, totalCount, onChange }) {
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize));
  return (
    <nav className="pagination" aria-label="Pages">
      <span>
        Page {page} of {pageCount} · {totalCount} total
      </span>
      <div className="row">
        <button type="button" className="button secondary" disabled={page <= 1} onClick={() => onChange(page - 1)}>
          Previous
        </button>
        <button
          type="button"
          className="button secondary"
          disabled={page >= pageCount}
          onClick={() => onChange(page + 1)}
        >
          Next
        </button>
      </div>
    </nav>
  );
}

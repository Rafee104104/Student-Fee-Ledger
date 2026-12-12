import React from 'react';
import { taka } from './format.js';

export function Notice({ value }) {
  if (!value) {
    return null;
  }

  return (
    <p role={value.ok ? 'status' : 'alert'} className={value.ok ? 'success' : 'error'}>
      {value.message}
    </p>
  );
}

export function Pending({ resource }) {
  if (!resource.error) {
    return <p role="status">Loading…</p>;
  }

  return (
    <div role="alert" className="error">
      {resource.error}{' '}
      <button type="button" onClick={resource.refresh}>
        Retry
      </button>
    </div>
  );
}

export function Table({ headers, children }) {
  return (
    <div className="scroll">
      <table>
        <thead>
          <tr>
            {headers.map(header => (
              <th scope="col" key={header}>
                {header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>{children}</tbody>
      </table>
    </div>
  );
}

export function NameOptions({ items }) {
  return (
    <>
      <option value="">Select…</option>
      {items.map(item => (
        <option key={item.id} value={item.id}>
          {item.name}
        </option>
      ))}
    </>
  );
}

export function Totals({ amounts }) {
  return (
    <div className="stats">
      {Object.entries(amounts).map(([label, amount]) => (
        <div key={label}>
          <small>{label}</small>
          <strong>{taka(amount)}</strong>
        </div>
      ))}
    </div>
  );
}

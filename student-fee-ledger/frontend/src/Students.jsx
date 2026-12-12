import React, { useEffect, useState } from 'react';
import { taka } from './format.js';
import { useResource } from './hooks.js';
import { Pending, Table } from './shared.jsx';

const headers = ['Student', 'Mobile', 'Program', 'Payable', 'Paid', 'Due'];

function SearchResults({ results, openStudent }) {
  if (!results.data) {
    return <Pending resource={results} />;
  }

  if (!results.data.length) {
    return <p>No matching students.</p>;
  }

  return (
    <Table headers={headers}>
      {results.data.map(student => (
        <tr key={student.id}>
          <td>
            <button className="link" onClick={() => openStudent(student.id)}>
              {student.name}
            </button>
          </td>
          <td>{student.mobile}</td>
          <td>{student.program}</td>
          <td>{taka(student.totalPayable)}</td>
          <td>{taka(student.totalPaid)}</td>
          <td>{taka(student.due)}</td>
        </tr>
      ))}
    </Table>
  );
}

export default function Students({ openStudent }) {
  const [search, setSearch] = useState('');
  const [query, setQuery] = useState('');

  useEffect(() => {
    const timer = setTimeout(() => setQuery(search.trim()), 250);
    return () => clearTimeout(timer);
  }, [search]);

  const results = useResource(`/students?q=${encodeURIComponent(query)}`);

  return (
    <>
      <h1>Students</h1>
      <section className="card">
        <label>
          Search by name or mobile
          <input
            type="search"
            value={search}
            onChange={event => setSearch(event.target.value)}
          />
        </label>
        <SearchResults results={results} openStudent={openStudent} />
      </section>
    </>
  );
}

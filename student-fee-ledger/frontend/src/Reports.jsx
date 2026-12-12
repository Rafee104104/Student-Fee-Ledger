import React, { useState } from 'react';
import { dhakaDay, dhakaTime, taka } from './format.js';
import { useResource } from './hooks.js';
import { Pending, Table, Totals } from './shared.jsx';

const collectionHeaders = ['Dhaka time', 'Receipt', 'Student', 'Entry', 'Amount', 'Reason'];

function DailyCollection({ branchId, date }) {
  const report = useResource(`/branches/${branchId}/collections?date=${date}`);
  if (!report.data) {
    return <Pending resource={report} />;
  }

  const { gross, reversed, net, entries } = report.data;

  return (
    <>
      <Totals amounts={{ Gross: gross, Reversals: reversed, Net: net }} />
      {entries.length === 0 ? (
        <p>No transactions on this date.</p>
      ) : (
        <Table headers={collectionHeaders}>
          {entries.map(entry => (
            <tr key={`${entry.kind}-${entry.paymentId}`}>
              <td>{dhakaTime(entry.eventTime)}</td>
              <td className="receipt">{entry.receipt}</td>
              <td>{entry.student}</td>
              <td>{entry.kind}</td>
              <td>{taka(entry.amount)}</td>
              <td>{entry.reason || '—'}</td>
            </tr>
          ))}
        </Table>
      )}
    </>
  );
}

function BranchDues({ branchId }) {
  const report = useResource(`/branches/${branchId}/dues`);
  if (!report.data) {
    return <Pending resource={report} />;
  }

  const { totalDue, programs } = report.data;
  return (
    <>
      <p>Total due <strong>{taka(totalDue)}</strong></p>
      {programs.length > 0 && (
        <Table headers={['Program', 'Students', 'Due']}>
          {programs.map(program => (
            <tr key={program.programId}>
              <td>{program.program}</td>
              <td>{program.students}</td>
              <td>{taka(program.due)}</td>
            </tr>
          ))}
        </Table>
      )}
    </>
  );
}

export default function Reports({ branchId }) {
  const [date, setDate] = useState(() => dhakaDay());

  if (!branchId) {
    return (
      <>
        <h1>Branch reports</h1>
        <p>Create and select a branch to view its reports.</p>
      </>
    );
  }

  return (
    <>
      <h1>Branch reports</h1>
      <section className="card">
        <h2>Daily collection</h2>
        <label>
          Report date · Dhaka
          <input
            type="date"
            required
            value={date}
            onChange={event => setDate(event.target.value)}
          />
        </label>

        {date ? <DailyCollection branchId={branchId} date={date} /> : <p>Select a date.</p>}
      </section>

      <section className="card">
        <h2>Outstanding by admission branch</h2>
        <BranchDues branchId={branchId} />
      </section>
    </>
  );
}

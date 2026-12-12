import React, { useState } from 'react';
import { flushSync } from 'react-dom';
import { request } from './api.js';
import { dhakaTime, taka } from './format.js';
import { Table } from './shared.jsx';

const headers = ['Receipt', 'Collection branch', 'Received in Dhaka', 'Amount', 'Reversal'];

function ReversalCell({ payment, editing, busy, onEdit, onCancel, onConfirm }) {
  if (payment.reversedAt) {
    return (
      <>
        <strong>Reversed</strong>
        <div>{dhakaTime(payment.reversedAt)}</div>
        <div>{payment.reason}</div>
      </>
    );
  }

  if (!editing) {
    return (
      <button className="plain" disabled={busy} onClick={() => onEdit(payment.id)}>
        Reverse
      </button>
    );
  }

  function handleSubmit(event) {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    onConfirm(payment.id, fields.get('reason'));
  }

  return (
    <form onSubmit={handleSubmit}>
      <label>
        Reason
        <input name="reason" maxLength="500" disabled={busy} required />
      </label>
      <div className="actions">
        <button disabled={busy}>Confirm reversal</button>
        <button type="button" className="plain" disabled={busy} onClick={onCancel}>
          Cancel
        </button>
      </div>
    </form>
  );
}

function PrintableReceipt({ student, payment }) {
  return (
    <section className="receipt-slip">
      <h1>Payment receipt</h1>
      <h2>{payment.receipt}</h2>
      <p>Collection branch · {payment.branch}</p>
      <p>Student · {student.name} · {student.mobile}</p>
      <p>Program · {student.program}</p>
      <p>Received · {dhakaTime(payment.receivedAt)} (Dhaka)</p>
      <p>Amount · <strong>{taka(payment.amount)}</strong></p>
      {payment.reversedAt && (
        <p>Reversed {dhakaTime(payment.reversedAt)} (Dhaka) · {payment.reason}</p>
      )}
    </section>
  );
}

export default function ReceiptHistory({ student, busy, submit, refresh }) {
  const [editingId, setEditingId] = useState(null);
  const [printable, setPrintable] = useState(null);

  function printReceipt(payment) {
    // Make the selected slip available before the browser captures the print layout.
    flushSync(() => setPrintable(payment));
    window.print();
    setPrintable(null);
  }

  function reversePayment(paymentId, reason) {
    submit(async () => {
      try {
        await request(`/payments/${paymentId}/reversal`, {
          method: 'POST',
          body: { reason },
        });
        setEditingId(null);
        return 'Payment reversed. The original receipt is retained.';
      } finally {
        // Another cashier may already have reversed this payment.
        refresh();
      }
    });
  }

  return (
    <>
      <section className="card">
        <h2>Receipts &amp; reversals</h2>
        {student.payments.length === 0 ? (
          <p>No payments recorded.</p>
        ) : (
          <Table headers={headers}>
            {student.payments.map(payment => (
              <tr key={payment.id}>
                <td className="receipt">
                  <div>{payment.receipt}</div>
                  <button className="link" onClick={() => printReceipt(payment)}>
                    Print receipt
                  </button>
                </td>
                <td>{payment.branch}</td>
                <td>{dhakaTime(payment.receivedAt)}</td>
                <td>{taka(payment.amount)}</td>
                <td>
                  <ReversalCell
                    payment={payment}
                    editing={editingId === payment.id}
                    busy={busy}
                    onEdit={setEditingId}
                    onCancel={() => setEditingId(null)}
                    onConfirm={reversePayment}
                  />
                </td>
              </tr>
            ))}
          </Table>
        )}
      </section>

      {printable && <PrintableReceipt student={student} payment={printable} />}
    </>
  );
}

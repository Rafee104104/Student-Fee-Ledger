import React, { useRef } from 'react';
import { request } from './api.js';
import { taka } from './format.js';
import { useResource, useSubmission } from './hooks.js';
import ReceiptHistory from './ReceiptHistory.jsx';
import { Notice, Pending, Table, Totals } from './shared.jsx';

function AdmissionFees({ student }) {
  return (
    <section className="card">
      <h2>Admission fees</h2>
      <p>Discount {student.discountPercent}% · {taka(student.totalDiscount)}</p>

      <Table headers={['Course', 'Original fee', 'Discount', 'Payable']}>
        {student.courses.map(course => (
          <tr key={course.courseId}>
            <td>{course.name}</td>
            <td>{taka(course.fee)}</td>
            <td>{taka(course.discount)}</td>
            <td>{taka(course.payable)}</td>
          </tr>
        ))}
      </Table>
    </section>
  );
}

function PaymentForm({ student, branchId, busy, submit, refresh }) {
  const attempt = useRef(null);

  function collectPayment(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const fields = new FormData(form);
    const payment = {
      branchId,
      amount: Number(fields.get('amount')),
      receivedAt: fields.get('receivedAt') || null,
    };

    submit(async () => {
      // On a lost response, resubmitting the same values must return the same receipt.
      const signature = JSON.stringify(payment);
      if (attempt.current?.signature !== signature) {
        attempt.current = { signature, key: crypto.randomUUID() };
      }

      const receipt = await request(`/students/${student.id}/payments`, {
        method: 'POST',
        body: payment,
        headers: { 'Idempotency-Key': attempt.current.key },
      });

      attempt.current = null;
      form.reset();
      refresh();
      return `Collected ${taka(receipt.amount)} · Receipt ${receipt.receipt}`;
    });
  }

  return (
    <form className="card" onSubmit={collectPayment}>
      <h2>Collect payment</h2>
      <div className="columns">
        <label>
          Amount (৳)
          <input name="amount" type="number" min="1" step="1" disabled={busy} required />
        </label>
        <label>
          Received at · Dhaka time (optional)
          <input name="receivedAt" type="datetime-local" step="1" disabled={busy} />
        </label>
      </div>
      <button disabled={busy || !branchId || student.due <= 0}>Collect payment</button>
    </form>
  );
}

export default function Detail({ studentId, branchId, onBack }) {
  const account = useResource(`/students/${studentId}`);
  const { busy, submit, notice } = useSubmission();
  const student = account.data;

  if (!student) {
    return <Pending resource={account} />;
  }

  return (
    <>
      <button className="link" onClick={onBack}>← Students</button>
      <h1>{student.name}</h1>
      <p>{student.mobile} · {student.program} · Admitted at {student.branch}</p>

      <Totals
        amounts={{
          Payable: student.totalPayable,
          Paid: student.totalPaid,
          Due: student.due,
        }}
      />
      <AdmissionFees student={student} />
      <PaymentForm
        student={student}
        branchId={branchId}
        busy={busy}
        submit={submit}
        refresh={account.refresh}
      />
      <Notice value={notice} />
      <ReceiptHistory
        student={student}
        busy={busy}
        submit={submit}
        refresh={account.refresh}
      />
    </>
  );
}

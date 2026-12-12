import React, { useRef, useState } from 'react';
import { request } from './api.js';
import { taka } from './format.js';
import { useSubmission } from './hooks.js';
import { NameOptions, Notice } from './shared.jsx';

const maximumCourses = 100;

function FeeField({ label }) {
  return (
    <label>
      {label}
      <input name="fee" type="number" min="0" max="10000000" step="1" required />
    </label>
  );
}

function CreateBranch({ onCreated }) {
  const { submit, busy, notice } = useSubmission();

  function handleSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const name = new FormData(form).get('name');

    submit(async () => {
      const branch = await request('/branches', { method: 'POST', body: { name } });
      form.reset();
      onCreated();
      return `Created ${branch.name} · receipt prefix ${branch.prefix}`;
    });
  }

  return (
    <form className="card" onSubmit={handleSubmit}>
      <h2>Create branch</h2>
      <label>
        Branch name
        <input name="name" maxLength="120" required />
      </label>
      <button disabled={busy}>Create branch</button>
      <Notice value={notice} />
    </form>
  );
}

function ChangeFee({ programs, onSaved }) {
  const [courseId, setCourseId] = useState('');
  const { submit, busy, notice } = useSubmission();

  const courses = programs.flatMap(program =>
    program.courses.map(course => ({
      ...course,
      name: `${program.name} / ${course.name}`,
    })),
  );
  const selected = courses.find(course => course.id === Number(courseId));

  function handleSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const fee = Number(new FormData(form).get('fee'));

    submit(async () => {
      await request(`/courses/${courseId}`, { method: 'PATCH', body: { fee } });
      form.elements.namedItem('fee').value = '';
      onSaved();
      return 'Course fee updated for future admissions.';
    });
  }

  return (
    <form className="card" onSubmit={handleSubmit}>
      <h2>Change course fee</h2>
      <label>
        Course
        <select
          required
          disabled={busy}
          value={courseId}
          onChange={event => setCourseId(event.target.value)}
        >
          <NameOptions items={courses} />
        </select>
      </label>

      {selected && <small>Current fee {taka(selected.fee)}</small>}
      <FeeField key={courseId} label="New fee (৳)" />
      <button disabled={busy || !selected}>Save fee</button>
      <Notice value={notice} />
    </form>
  );
}

function CreateProgram({ onCreated }) {
  const { submit, busy, notice } = useSubmission();
  const [rowIds, setRowIds] = useState([0]);
  const nextRowId = useRef(1);

  function addCourse() {
    const id = nextRowId.current++;
    setRowIds(previous => [...previous, id]);
  }

  function removeCourse(id) {
    setRowIds(previous => previous.filter(rowId => rowId !== id));
  }

  function handleSubmit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const fields = new FormData(form);
    const fees = fields.getAll('fee');
    const courses = fields.getAll('course').map((name, index) => ({
      name,
      fee: Number(fees[index]),
    }));

    submit(async () => {
      await request('/programs', {
        method: 'POST',
        body: { name: fields.get('name'), courses },
      });
      form.reset();
      setRowIds([0]);
      onCreated();
      return 'Program and courses created.';
    });
  }

  return (
    <form className="card" onSubmit={handleSubmit}>
      <h2>Create program</h2>
      <label>
        Program name
        <input name="name" maxLength="120" required />
      </label>

      {rowIds.map((id, index) => (
        <div className="course-row" key={id}>
          <label>
            Course {index + 1}
            <input name="course" maxLength="120" required />
          </label>
          <FeeField label="Fee (৳)" />
          {rowIds.length > 1 && (
            <button
              type="button"
              className="plain"
              disabled={busy}
              onClick={() => removeCourse(id)}
            >
              Remove
            </button>
          )}
        </div>
      ))}

      <div className="actions">
        <button
          type="button"
          className="plain"
          disabled={busy || rowIds.length >= maximumCourses}
          onClick={addCourse}
        >
          Add course
        </button>
        <button disabled={busy}>Save program</button>
      </div>
      <Notice value={notice} />
    </form>
  );
}

export default function Setup({ programs, refreshBranches, refreshPrograms }) {
  return (
    <>
      <h1>Branch &amp; program setup</h1>
      <div className="columns">
        <CreateBranch onCreated={refreshBranches} />
        <ChangeFee programs={programs} onSaved={refreshPrograms} />
      </div>
      <CreateProgram onCreated={refreshPrograms} />
    </>
  );
}

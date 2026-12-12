import React, { useState } from 'react';
import { request } from './api.js';
import { taka } from './format.js';
import { useSubmission } from './hooks.js';
import { NameOptions, Notice } from './shared.jsx';

export default function Admission({ programs, branchId, openStudent }) {
  const [programId, setProgramId] = useState('');
  const [courseIds, setCourseIds] = useState([]);
  const { submit, busy, notice } = useSubmission();

  if (!programs.length || !branchId) {
    return (
      <>
        <h1>Admission</h1>
        <p>Create a branch and program in Setup, then select the admission branch above.</p>
      </>
    );
  }

  const program = programs.find(item => item.id === Number(programId));

  function changeProgram(event) {
    setProgramId(event.target.value);
    setCourseIds([]);
  }

  function toggleCourse(courseId, checked) {
    if (checked) {
      setCourseIds(previous => [...previous, courseId]);
    } else {
      setCourseIds(previous => previous.filter(id => id !== courseId));
    }
  }

  function handleSubmit(event) {
    event.preventDefault();
    const fields = new FormData(event.currentTarget);
    const admission = {
      name: fields.get('name'),
      mobile: fields.get('mobile'),
      branchId,
      programId: Number(programId),
      courseIds,
      discountPercent: Number(fields.get('discount')),
    };

    submit(async () => {
      const student = await request('/students', { method: 'POST', body: admission });
      openStudent(student.id);
    });
  }

  return (
    <>
      <h1>Student admission</h1>
      <form className="card" onSubmit={handleSubmit}>
        <div className="columns">
          <label>
            Student name
            <input name="name" maxLength="120" required />
          </label>
          <label>
            Mobile number
            <input type="tel" name="mobile" placeholder="01712345678" required />
          </label>
        </div>

        <label>
          Program
          <select required value={programId} onChange={changeProgram}>
            <NameOptions items={programs} />
          </select>
        </label>

        <fieldset>
          <legend>Courses</legend>
          {!program && <small>Select a program to see its courses.</small>}
          {program?.courses.map(course => (
            <label className="check" key={course.id}>
              <input
                type="checkbox"
                checked={courseIds.includes(course.id)}
                onChange={event => toggleCourse(course.id, event.target.checked)}
              />
              {course.name} · {taka(course.fee)}
            </label>
          ))}
        </fieldset>

        <label>
          Discount (%)
          <input
            name="discount"
            type="number"
            min="0"
            max="100"
            step="0.01"
            defaultValue="0"
            required
          />
        </label>
        <button disabled={busy || !courseIds.length}>Save admission</button>
        <Notice value={notice} />
      </form>
    </>
  );
}

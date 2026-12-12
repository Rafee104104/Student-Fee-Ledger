import React, { useEffect, useState } from 'react';
import Admission from './Admission.jsx';
import Detail from './Detail.jsx';
import Reports from './Reports.jsx';
import Setup from './Setup.jsx';
import Students from './Students.jsx';
import { useResource } from './hooks.js';
import { Pending } from './shared.jsx';

const pages = ['Setup', 'Admission', 'Students', 'Reports'];

function Header({ branches, branchId, onBranchChange }) {
  return (
    <header>
      <div className="wrap bar">
        <span className="brand">Student Fee Ledger</span>
        <label className="branch">
          Cashier branch
          <select
            value={branchId || ''}
            onChange={event => onBranchChange(Number(event.target.value))}
          >
            {branches.length === 0 && <option value="">Create a branch</option>}
            {branches.map(branch => (
              <option key={branch.id} value={branch.id}>
                {branch.name} · {branch.prefix}
              </option>
            ))}
          </select>
        </label>
      </div>
    </header>
  );
}

export default function App() {
  const [page, setPage] = useState('Setup');
  const [studentId, setStudentId] = useState(null);
  const [branchId, setBranchId] = useState(null);
  const branches = useResource('/branches');
  const programs = useResource('/programs');

  // Keep the same counter when a new branch sorts before the selected one.
  useEffect(() => {
    if (!branchId && branches.data?.length) {
      setBranchId(branches.data[0].id);
    }
  }, [branchId, branches.data]);

  function openStudent(id) {
    setStudentId(id);
    setPage('Details');
  }

  function renderPage() {
    if (!branches.data) {
      return <Pending resource={branches} />;
    }

    if ((page === 'Setup' || page === 'Admission') && !programs.data) {
      return <Pending resource={programs} />;
    }

    switch (page) {
      case 'Setup':
        return (
          <Setup
            programs={programs.data}
            refreshBranches={branches.refresh}
            refreshPrograms={programs.refresh}
          />
        );
      case 'Admission':
        return (
          <Admission
            programs={programs.data}
            branchId={branchId}
            openStudent={openStudent}
          />
        );
      case 'Students':
        return <Students openStudent={openStudent} />;
      case 'Details':
        return (
          <Detail
            key={studentId}
            studentId={studentId}
            branchId={branchId}
            onBack={() => setPage('Students')}
          />
        );
      case 'Reports':
        return <Reports branchId={branchId} />;
    }
  }

  const activeTab = page === 'Details' ? 'Students' : page;

  return (
    <>
      <Header
        branches={branches.data ?? []}
        branchId={branchId}
        onBranchChange={setBranchId}
      />

      <div className="wrap">
        <nav aria-label="Main navigation">
          {pages.map(tab => (
            <button
              key={tab}
              aria-current={tab === activeTab ? 'page' : undefined}
              onClick={() => setPage(tab)}
            >
              {tab}
            </button>
          ))}
        </nav>
        <main>{renderPage()}</main>
      </div>
    </>
  );
}

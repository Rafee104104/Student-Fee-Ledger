import { useEffect, useRef, useState } from 'react';
import { request } from './api.js';

export function useResource(path) {
  const [revision, setRevision] = useState(0);
  const [result, setResult] = useState(null);

  function refresh() {
    setRevision(previous => previous + 1);
  }

  useEffect(() => {
    if (!path) {
      return;
    }

    const controller = new AbortController();
    const { signal } = controller;

    async function load() {
      try {
        const data = await request(path, { signal });
        if (!signal.aborted) {
          setResult({ path, data, error: null });
        }
      } catch (error) {
        if (!signal.aborted) {
          setResult({ path, data: null, error: error.message });
        }
      }
    }

    load();
    return () => controller.abort();
  }, [path, revision]);

  // Hide an old search or branch result as soon as the URL changes.
  const current = result?.path === path ? result : null;
  return { data: current?.data, error: current?.error, refresh };
}

export function useSubmission() {
  const inFlight = useRef(false);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState(null);

  async function submit(action) {
    // A second click can arrive before React disables the button.
    if (inFlight.current) {
      return;
    }

    inFlight.current = true;
    setBusy(true);
    setNotice(null);

    try {
      const message = await action();
      if (message) {
        setNotice({ ok: true, message });
      }
    } catch (error) {
      setNotice({ ok: false, message: error.message });
    } finally {
      inFlight.current = false;
      setBusy(false);
    }
  }

  return { busy, notice, submit };
}

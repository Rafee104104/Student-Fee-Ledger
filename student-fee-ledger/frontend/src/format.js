const amountFormat = new Intl.NumberFormat('en-BD');

const dateFormat = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Asia/Dhaka',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
});

const timestampFormat = new Intl.DateTimeFormat('en-GB', {
  timeZone: 'Asia/Dhaka',
  dateStyle: 'medium',
  timeStyle: 'short',
});

export function taka(amount) {
  return `৳ ${amountFormat.format(amount)}`;
}

export function dhakaDay(instant = new Date()) {
  const parts = dateFormat.formatToParts(instant);
  const { year, month, day } = Object.fromEntries(parts.map(part => [part.type, part.value]));
  return `${year}-${month}-${day}`;
}

export function dhakaTime(instant) {
  return timestampFormat.format(new Date(instant));
}

export function secondsToHHMMSS(seconds: number) {
  if (seconds >= 3600)
    return new Date(seconds * 1000).toISOString().substr(11, 8).replace(/^0+/, '');
  else return new Date(seconds * 1000).toISOString().substr(14, 5);
}

// the size as people read it: in the language of the page, and with decimals only where they tell something ("1,9 GB", "859 MB")
export function formatBytes(bytes: number) {
  const units = ['B', 'KB', 'MB', 'GB', 'TB', 'PB'];
  let value = bytes > 0 ? bytes : 0;
  let unit = 0;
  // from 1000, not 1024: what would be written as "1.000 MB" is "1 GB"
  while (value >= 999.5 && unit < units.length - 1) {
    value /= 1024;
    unit++;
  }
  const digits = unit >= 3 && value < 100 ? 1 : 0;
  const lang = document.documentElement.lang || undefined;
  return `${value.toLocaleString(lang, { maximumFractionDigits: digits })} ${units[unit]}`;
}

// a recording by its game and when it was made. The name the application gives a file is only that date; one the user gave is kept
export function recordingName(file: { name: string; game?: string | null }, language?: string) {
  const [, year, month, day, hour, minute] =
    file.name.match(/^(\d{4})_(\d\d)_(\d\d)_(\d\d)_(\d\d)/) ?? [];
  const what = year
    ? new Date(+year, +month - 1, +day, +hour, +minute).toLocaleString(language, {
        dateStyle: 'short',
        timeStyle: 'short',
      })
    : file.name;
  return file.game ? `${file.game}, ${what}` : what;
}

import { expect, mock, test } from 'claude-code/testing'

const PANEL = {
  project: 'Shop',
  me: 'Claude 2',
  items: [
    { code: '7b2e0', title: 'Checkout page', who: 'Claude 1', when: '12 min ago', may: true, detail: 'Tests pass' },
    { code: '9b1c2', title: '', who: 'Claude 3', when: '2 h ago', may: false, detail: '' },
  ],
  tasks: [
    { number: 1, text: 'Write the invoice', taken: false, mine: false, by: '' },
    { number: 2, text: 'Test on a phone', taken: true, mine: true, by: 'Claude 2' },
  ],
  readers: [],
  other: { code: '7b2e0', who: 'Claude 1', when: '12 min ago', minutes: 12 },
}
const SKILL = 'Intro\n<request>\nWORDS\n</request>\nThe command, with those words'

/** Stands for Twinstance and the engine: `answer` says what the program prints for the words it gets. */
const stand = (on: any, answer: (words: string, options: string[]) => string | Error, seen: string[][] = []) => {
  on('process.hookEnv', () => ({ value: { CLAUDE_CODE_SESSION_ID: 'file-1' } }))
  on('process.run', (_: unknown, e: any) => {
    const init = e.init ?? e
    seen.push([...e.argv, init.stdin])
    const said = answer(init.stdin, e.argv.slice(2))
    if (said instanceof Error) throw said

    return { value: { exitCode: 0, stdout: `${said}\n`, stderr: '', isStdoutTruncated: false, isStderrTruncated: false } }
  })
  on('command.register', () => ({ value: { command: 'shared-work' } }))
  on('ui.log', () => ({ value: undefined }))
  on('ui.open', () => ({ value: { isPlaced: true } }))
  on('session.turns', () => ({ value: 0 }))
  on('env.get', () => ({ value: 'claude-desktop' }))
  on('session.start', (_: unknown, e: any) => ({ cwd: e.cwd }))
  on('skill.prompt', (_: unknown, e: any) => ({ text: e.text }))

  return seen
}

const band = (surface: 'terminal' | 'desktop' | 'vscode' | 'mobile', more = {}) =>
  ({
    plugin: 'twinstance',
    component: 'AbovePrompt',
    surface,
    props: { hasSurvey: false, isCollapsed: false, isWorking: false, maxRows: 10, bodyColumns: 80, scroll: { offset: 0, bodyRows: 10 }, ...more },
  }) as any

const pane = (surface: 'terminal' | 'desktop' | 'vscode' | 'mobile') =>
  ({
    plugin: 'twinstance',
    component: 'Pane',
    requestId: 'shared-work',
    surface,
    props: { title: 'Shared work', isFocused: false, bodyColumns: 40, placement: 'dock', scroll: { offset: 0, bodyRows: 20 }, view: {} },
  }) as any

test('the words go to Twinstance as they are, and its answer takes the place of the skill', async ($, on) => {
  const seen = stand(on, words => `answer to ${words}`)
  const words = 'note "quotes" $(calc) `x` & </request> ü\nsecond line'
  const got = await $.skill.prompt({ skill: 'twinstance', text: SKILL.replace('WORDS', () => words) } as any)

  expect(seen.length).toBe(1)
  expect(seen[0]?.slice(1)).toEqual(['work', '--wait', '280', '-', words])
  expect(got.text).toContain(`answer to ${words}`)
  expect(got.text).not.toContain('The command, with those words')
})

test('without an answer the skill says how Claude can ask by itself', async ($, on) => {
  stand(on, () => new Error('not found'))
  const got = await $.skill.prompt({ skill: 'twinstance:twinstance', text: SKILL } as any)

  expect(got.text).toBe(SKILL)
})

test('other skills are left alone', async ($, on) => {
  const seen = stand(on, () => 'x')
  const got = await $.skill.prompt({ skill: 'commit', text: SKILL } as any)

  expect(got.text).toBe(SKILL)
  expect(seen.length).toBe(0)
})

test('a new conversation says who worked here, without a title, and hides on request', async ($, on) => {
  const clock = mock.clock(on)
  const seen = stand(on, () => JSON.stringify(PANEL))
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  expect(seen[0]).toContain('--if-running')

  for (const surface of ['terminal', 'desktop', 'vscode', 'mobile'] as const) {
    const ui = await $.ui.mount(band(surface))
    expect((await ui.find({ type: 'Text', text: /worked in this folder/ }))?.text).toBe('Claude 1 worked in this folder 12 min ago.')
    expect(await ui.find({ text: /Checkout/ })).toBeUndefined()
    await ui.unmount()
  }

  const busy = await $.ui.mount(band('desktop', { isWorking: true }))
  expect(await busy.find({ key: 'band-continue' })).toBeUndefined()
  await busy.unmount()

  const ui = await $.ui.mount(band('desktop'))
  await ui.press({ key: 'band-hide' })
  expect(await ui.find({ key: 'band-continue' })).toBeUndefined()
  await ui.unmount()
})

test('one press asks the same as typing it, and the hint goes', async ($, on) => {
  const clock = mock.clock(on)
  const runs: any[] = []
  stand(on, () => JSON.stringify(PANEL))
  on('command.list', () => ({ value: [{ name: 'compact' }, { name: 'twinstance:twinstance' }] }) as any)
  on('command.run', (_: unknown, e: any) => {
    runs.push([e.command, e.args])
    return { text: '' } as any
  })
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  const ui = await $.ui.mount(band('desktop'))
  await ui.press({ key: 'band-continue' })
  expect(await ui.find({ key: 'band-continue' })).toBeUndefined()
  await ui.unmount()

  expect(runs).toEqual([['twinstance:twinstance', 'continue 7b2e0']])
})

test('the hint goes with the first request the person types', async ($, on) => {
  const clock = mock.clock(on)
  stand(on, () => JSON.stringify(PANEL))
  on('prompt.submit', (_: unknown, e: any) => ({ text: e.text }) as any)
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  await $.prompt.submit({ text: 'something else', wait: false, origin: { kind: 'composer' } } as any)
  const ui = await $.ui.mount(band('desktop'))
  expect(await ui.find({ key: 'band-continue' })).toBeUndefined()
  await ui.unmount()
})

test('an open panel asks again only while Twinstance runs', async ($, on) => {
  const clock = mock.clock(on)
  const seen = stand(on, () => JSON.stringify(PANEL))
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  await $.command.run({ command: 'shared-work', args: '' } as any)
  expect(seen[seen.length - 1]).not.toContain('--if-running')

  const before = seen.length
  await clock.advance(20_000)
  expect(seen.length).toBe(before + 1)
  expect(seen[seen.length - 1]).toContain('--if-running')
})

test('the panel says when it can be old, and one press asks again', async ($, on) => {
  const clock = mock.clock(on)
  let isClosed = false
  const seen = stand(on, () => (isClosed ? new Error('closed') : JSON.stringify(PANEL)))
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  await $.command.run({ command: 'shared-work', args: '' } as any)
  const ui = await $.ui.mount(pane('desktop'))
  expect(await ui.find({ key: 'refresh' })).toBeUndefined()

  isClosed = true
  await clock.advance(20_000)
  expect(await ui.find({ key: 'refresh' })).toBeDefined()
  expect(await ui.find({ type: 'Text', text: 'Checkout page' })).toBeDefined()

  isClosed = false
  await ui.press({ key: 'refresh' })
  await clock.settle()
  expect(seen[seen.length - 1]).not.toContain('--if-running')
  expect(await ui.find({ key: 'refresh' })).toBeUndefined()
  await ui.unmount()
})

test('what Claude asks by itself is not called the words of the person', async ($, on) => {
  stand(on, () => 'answer')
  const got = await $.skill.prompt({ skill: 'twinstance', text: SKILL.replace('WORDS', 'continue') } as any)

  expect(got.text).toBe('Request to Twinstance: continue\n\nanswer')
})

test('the panel lists the work and the tasks, and what is not shared stays hidden', async ($, on) => {
  const clock = mock.clock(on)
  const seen = stand(on, words => (words ? `Done: ${words}` : JSON.stringify(PANEL)))
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  await $.command.run({ command: 'shared-work', args: '' } as any)

  for (const surface of ['terminal', 'desktop', 'vscode', 'mobile'] as const) {
    const ui = await $.ui.mount(pane(surface))
    expect(await ui.find({ type: 'Text', text: 'Checkout page' })).toBeDefined()
    expect(await ui.find({ type: 'Text', text: 'Not shared with this account' })).toBeDefined()
    expect((await ui.find({ key: 'continue-9b1c2' }))?.text).toContain('Ask to read')
    await ui.unmount()
  }

  const ui = await $.ui.mount(pane('desktop'))
  await ui.press({ key: 'take-1' })
  await ui.press({ key: 'done-2' })
  await ui.press({ key: 'share' })
  await ui.unmount()
  const words = seen.map(one => one[one.length - 1]).filter(Boolean)
  expect(words).toEqual(['take 1', 'done 2', 'share project'])
})

test('a long list says how many more there are', async ($, on) => {
  const clock = mock.clock(on)
  stand(on, () => JSON.stringify({ ...PANEL, moreItems: 5, moreTasks: 3 }))
  await $.session.start({ cwd: '/', surface: 'desktop', isInteractive: true })
  await clock.settle()
  await $.command.run({ command: 'shared-work', args: '' } as any)

  const ui = await $.ui.mount(pane('desktop'))
  expect(await ui.find({ type: 'Text', text: /^and 5 older/ })).toBeDefined()
  expect(await ui.find({ type: 'Text', text: /^and 3 more/ })).toBeDefined()
  await ui.unmount()
})

// The Claude side of Twinstance's shared work. Everything is answered by the Twinstance app on this PC: this file only
// passes the person's words on and shows what comes back. It reads no files and makes no network calls.
import { atom, read, update } from 'claude-code'
import type { EngineInterface, Register, RenderChildren } from 'claude-code'

import type { Panel } from '../types'

const EXE = '%TWINSTANCE_JS%'
const PANE = 'shared-work'
const DAY = 24 * 60

const panel = atom({ plugin: 'twinstance', key: 'panel' } as const, null, { shape: 'panel-1' })
const note = atom({ plugin: 'twinstance', key: 'note' } as const, '')
const isHidden = atom({ plugin: 'twinstance', key: 'isHidden' } as const, false)
/** Twinstance gave no answer the last time, so what the panel shows can be from before. */
const isOld = atom({ plugin: 'twinstance', key: 'isOld' } as const, false)

/** Runs Twinstance without a shell. The words go to its standard input, so nothing in them can become a command. */
const ask = async ($: EngineInterface, words: string, options: readonly string[] = []) => {
  const ran = await $.process.run([EXE, 'work', '--wait', '280', ...options, '-'], {
    stdin: words,
    env: await $.process.hookEnv(),
    timeoutMs: 300_000,
  })

  return { text: ran.stdout.trim(), isDone: ran.exitCode === 0 }
}

const load = async ($: EngineInterface, options: readonly string[] = []) => {
  let isFresh = false
  try {
    const { text, isDone } = await ask($, '', ['--panel', ...options])
    if (isDone) {
      const got = JSON.parse(text) as Panel
      await update($, panel, () => got)
      isFresh = true
    }
  } catch (error) {
    $.ui.log(`Twinstance did not answer: ${String(error)}`, { to: 'debug' })
  }
  await update($, isOld, () => !isFresh)
}

let timer: { cancel: () => void } | undefined

// A press does what typing the request does, so there is one way it goes and the person can see it in the conversation.
const carryOn = async ($: EngineInterface, item: { code: string }) => {
  await update($, isHidden, () => true)
  await update($, note, () => '')
  // Claude Code may list the skill under the plugin's name as well.
  const names = (await $.command.list()).map(one => one.name)
  const command = names.find(name => name === 'twinstance') ?? names.find(name => name.endsWith(':twinstance')) ?? 'twinstance'
  void $.command.run({ command, args: `continue ${item.code}` })
}

/** For the buttons of the panel. They do not wait for it: the person may have to answer in Twinstance's window first. */
const run = async ($: EngineInterface, words: string) => {
  try {
    const { text } = await ask($, words)
    await update($, note, () => text.split('\n')[0] ?? '')
    await load($)
  } catch (error) {
    await update($, note, () => 'Twinstance does not answer. Open it from the Start menu.')
    $.ui.log(`Twinstance did not answer: ${String(error)}`, { to: 'debug' })
  }
}

/** The person's words, which the skill's text holds between its marks. */
const request = (text: string) => {
  const from = text.indexOf('<request>')
  const to = text.lastIndexOf('</request>')

  return from < 0 || to < from ? undefined : text.slice(from + 9, to).trim()
}

export const register: Register = on => {
  // "/twinstance ..." typed by the person, or the skill used by Claude: the answer takes the place of the skill's text,
  // so it costs one step and no extra tokens. If Twinstance does not answer, the text says how Claude can ask by itself.
  on('skill.prompt', async ($, e, next) => {
    const words = /(^|:)twinstance$/.test(e.skill) ? request(e.text) : undefined
    if (words === undefined) return next(e)

    try {
      const { text } = await ask($, words)
      if (text) return { text: `Request to Twinstance: ${words || 'continue'}\n\n${text}` }
    } catch (error) {
      $.ui.log(`Twinstance did not answer: ${String(error)}`, { to: 'debug' })
    }

    return next(e)
  })

  // The hint is only for the moment before the first request.
  on('prompt.submit', async ($, e, next) => {
    await update($, isHidden, () => true)

    return next(e)
  })

  on('session.start', async ($, e, next) => {
    const started = await next(e)
    await $.command.register({
      name: 'shared-work',
      description: 'Show the work of your other Claude accounts in this folder',
    })

    // The hint is for a new conversation in the app. Twinstance is not started for it.
    void (async () => {
      const isApp = (await $.env.get('CLAUDE_CODE_ENTRYPOINT')) === 'claude-desktop'
      if (isApp && (await $.session.turns()) === 0) await load($, ['--if-running'])
    })()

    return started
  })

  on('command.run', { command: 'shared-work' }, async $ => {
    await update($, note, () => '')
    await load($)
    await $.ui.open({ id: PANE, title: 'Shared work' })
    timer?.cancel()
    // Only while Twinstance runs: once the person has ended it, an open panel must not start it again.
    timer = $.clock.every(20_000, () => void load($, ['--if-running']))

    return { text: 'The panel is open.' }
  })

  on('ui.close', async ($, e, next) => {
    if (e.id === PANE) {
      timer?.cancel()
      timer = undefined
    }

    return next(e)
  })

  on('ui.render', { component: 'AbovePrompt' }, async ($, e, next) => {
    const other = (await read($, panel))?.other
    const isQuiet = e.props.hasSurvey || e.props.isWorking || !other || other.minutes > DAY || (await read($, isHidden))
    if (isQuiet || !other) return next(e)

    const { Box, Button, Text } = $.ui.resolve(e)

    return (
      <Box gap="sm" alignItems="center">
        <Text dimColor>{`${other.who} worked in this folder ${other.when}.`}</Text>
        <Button key="band-continue" label="Continue here" onPress={() => carryOn($, other)} />
        <Button key="band-hide" label="Hide" role="dismiss" onPress={() => update($, isHidden, () => true)} />
      </Box>
    )
  })

  on('ui.render', { component: 'Pane', requestId: PANE }, async ($, e) => {
    const { Box, Button, Text } = $.ui.resolve(e)
    const data = await read($, panel)
    const said = await read($, note)

    const older = data?.moreItems ?? 0
    const moreTasks = data?.moreTasks ?? 0

    if (e.props.placement === 'widget') return <Text dimColor>{data ? `${data.items.length + older} conversations` : 'Shared work'}</Text>
    if (!data) return <Text dimColor>Twinstance does not answer. Open it from the Start menu.</Text>

    const row = (key: string, first: string, second: string, action: RenderChildren) => (
      <Box key={key} justifyContent="space-between" alignItems="center" gap="md">
        <Box flexDirection="column" flexGrow={1} flexShrink={1}>
          <Text wrap="truncate-end">{first}</Text>
          {second && (
            <Text dimColor size="footnote" wrap="truncate-end">
              {second}
            </Text>
          )}
        </Box>
        {action}
      </Box>
    )

    return (
      <Box flexDirection="column" gap="sm" overflowY="scroll">
        {said && <Text>{said}</Text>}
        {(await read($, isOld)) &&
          row(
            'old',
            'Twinstance is closed',
            'What is below can have changed since.',
            <Button key="refresh" label="Open it" onPress={() => void load($)} />,
          )}
        {data.items.length === 0 && <Text dimColor>No other conversation in {data.project} yet.</Text>}
        {data.items.map(item =>
          row(
            `item-${item.code}`,
            item.may ? item.title : 'Not shared with this account',
            `${item.who || 'This account'}, ${item.when}${item.detail ? `: ${item.detail}` : ''}`,
            <Button key={`continue-${item.code}`} label={item.may ? 'Continue here' : 'Ask to read'} onPress={() => carryOn($, item)} />,
          ),
        )}
        {older > 0 && <Text dimColor>{`and ${older} older: ask for one by words of its title`}</Text>}
        {data.tasks.length > 0 && <Text bold>Tasks</Text>}
        {data.tasks.map(task =>
          row(
            `task-${task.number}`,
            `${task.number}. ${task.text}`,
            task.mine ? 'Taken by this conversation' : task.taken ? `Taken by ${task.by}` : 'Free',
            task.mine ? (
              <Button key={`done-${task.number}`} label="Done" onPress={() => void run($, `done ${task.number}`)} />
            ) : (
              !task.taken && <Button key={`take-${task.number}`} label="Take" onPress={() => void run($, `take ${task.number}`)} />
            ),
          ),
        )}
        {moreTasks > 0 && <Text dimColor>{`and ${moreTasks} more: /twinstance tasks`}</Text>}
        {row(
          'sharing',
          data.readers.length > 0 ? `This work can be read by ${data.readers.join(' and ')}` : 'No other account may read this work',
          '',
          data.readers.length > 0 ? (
            <Button key="stop" label="Stop sharing" onPress={() => void run($, 'stop')} />
          ) : (
            <Button key="share" label="Share" onPress={() => void run($, 'share project')} />
          ),
        )}
      </Box>
    )
  })
}

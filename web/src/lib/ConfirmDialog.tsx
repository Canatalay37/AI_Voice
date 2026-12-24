import { Button, Group, Modal, Stack, Text } from "@mantine/core";

/** "Are you sure?" window for actions that cannot be undone (delete, deactivate). */
export function ConfirmDialog({ opened, title, message, confirmLabel, onConfirm, onClose }: {
  opened: boolean; title: string; message: string; confirmLabel: string; onConfirm: () => void; onClose: () => void;
}) {
  return (
    <Modal opened={opened} onClose={onClose} title={title} centered>
      <Stack>
        <Text>{message}</Text>
        <Group justify="flex-end">
          <Button variant="default" onClick={onClose}>Vazgeç</Button>
          <Button color="red" onClick={() => { onConfirm(); onClose(); }}>{confirmLabel}</Button>
        </Group>
      </Stack>
    </Modal>
  );
}

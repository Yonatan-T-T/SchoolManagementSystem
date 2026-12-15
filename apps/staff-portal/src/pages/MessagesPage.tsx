import React, { useState } from "react";
import { MessagingView } from "@sms/ui";
import { useMessageThreads, useThread, useContacts, useStartThreadMutation, useReplyMutation } from "@sms/api-client";

const errText = (e: unknown) => (e as { response?: { data?: { detail?: string; title?: string } } })?.response?.data?.detail
  ?? (e as { response?: { data?: { title?: string } } })?.response?.data?.title ?? "Could not send the message.";

export const MessagesPage: React.FC = () => {
  const [selected, setSelected] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [error, setError] = useState<string | null>(null);
  const threads = useMessageThreads();
  const thread = useThread(selected);
  const contacts = useContacts(search);
  const start = useStartThreadMutation();
  const reply = useReplyMutation(selected ?? "");

  return (
    <MessagingView
      threads={threads.data}
      loading={threads.isLoading}
      selectedId={selected}
      onSelect={(id) => { setSelected(id); setError(null); }}
      thread={thread.data}
      contacts={contacts.data}
      onSearchContacts={setSearch}
      error={error}
      onStart={(v) => start.mutateAsync(v).catch((e) => { setError(errText(e)); throw e; })}
      onReply={(b) => reply.mutateAsync(b).catch((e) => { setError(errText(e)); throw e; })}
    />
  );
};

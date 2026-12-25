(function(url, text, previous, send) {
  if (location.href !== url) return 'Page changed';
  const visible = el => el && el.getClientRects().length && getComputedStyle(el).visibility !== 'hidden' &&
    !el.closest('[inert],[aria-hidden=true]') && !el.disabled && !el.readOnly;
  const blocked=[...document.querySelectorAll('[role=dialog],dialog[open],[aria-modal=true]')].some(el=>visible(el)&&/sign in to continue|log in to continue|sign in to use|login required/i.test(el.innerText));
  if(blocked)return 'Sign in required';
  if(send==='access')return 'Available';
  const labels = el => ['placeholder','aria-label','data-placeholder','title','name','id'].map(k=>el.getAttribute(k)||'').join(' ');
  const chat = /prompt|ask|message|chat|describe|reply|imagine|follow.up|talk to|type here|tell us/i;
  const wrong = /search chats|search history|password|email|username|sign.in|phone number|verification|rename|comment|caption|negative.prompt/i;
  const editors = [...document.querySelectorAll('textarea,[contenteditable="true"],[contenteditable="plaintext-only"],input[type=text],input:not([type])')].filter(el=>{
    if(!visible(el)||el.closest('form:has(input[type=password])')||wrong.test(labels(el)))return false;
    if(el.matches('#prompt-textarea,#chat-input,.ProseMirror,.ql-editor,[data-lexical-editor=true],textarea[data-id=root]'))return true;
    return chat.test(labels(el)) || (el.matches('textarea,[contenteditable]') && !/search/i.test(labels(el)) &&
      !!el.closest('form:has(button[type=submit]),[class*=composer i],[class*=chat-input i],[class*=prompt-input i]'));
  });
  if(!editors.length)return 'Open a chat';
  const box=editors.find(el=>el.id==='prompt-textarea') || (editors.length===1?editors[0]:null);
  if(!box)return 'Multiple inputs';
  const norm=s=>s.replace(/\r\n?/g,'\n').replace(/^[\u200b\u200c\ufeff]+|[\u200b\u200c\ufeff]+$/g,'').replace(/\u200b/g,'').trim();
  const read=()=>norm(box.isContentEditable?box.innerText:box.value);
  const want=norm(text), old=read();
  if(send==='verify')return old===want?'Filled':'Check input';
  if(send==='result')return old===''?'Submitted':'Check send';
  if(old && old!==want && old!==norm(previous))return 'Draft protected';
  if(!send){
    if(old===want)return 'Filled';
    if(box.isContentEditable){
      box.focus({preventScroll:true});
      const sel=window.getSelection(),range=document.createRange();
      range.selectNodeContents(box);sel.removeAllRanges();sel.addRange(range);
      if(['www.perplexity.ai','perplexity.ai'].includes(location.hostname)&&want){
        const transfer=new DataTransfer();transfer.setData('text/plain',text);
        if(!box.dispatchEvent(new ClipboardEvent("paste",{clipboardData:transfer,bubbles:true,cancelable:true})))return 'Filling';
      }
      if(!document.execCommand(want?'insertText':'delete',false,text)){
        box.textContent=text;
        box.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:text}));
      }
    }else{
      const proto=box.tagName==='TEXTAREA'?HTMLTextAreaElement.prototype:HTMLInputElement.prototype;
      Object.getOwnPropertyDescriptor(proto,'value').set.call(box,text);
      box.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:text}));
      box.dispatchEvent(new Event('change',{bubbles:true}));
    }
    return read()===want?'Filled':'Check input';
  }
  if(!want||read()!==want)return 'Check input';
  const candidates = scope=>[...scope.querySelectorAll('button,[role=button],input[type=submit]')].filter(el=>{
    if(!visible(el)||el.matches('[aria-busy=true],[data-disabled=true]')||el.getAttribute('aria-disabled')==='true'||el.closest('[disabled]'))return false;
    const label=(el.getAttribute('aria-label')||el.getAttribute('title')||el.innerText||'').trim();
    if(/stop|cancel|voice|feedback|share|upgrade|sign in|publish|invite|send to/i.test(label))return false;
    if(location.hostname==='chat.deepseek.com'&&el.matches('[role=button].ds-button--circle.ds-button--primary.ds-button--filled')&&el.querySelector('svg')&&el.tabIndex===0&&!el.classList.contains('ds-button--disabled'))return true;
    return el.matches('[data-testid=send-button],[data-testid=send-message-button],#send-button,.send-button,[data-test-id=send-button]') ||
      /^(send|send message|send prompt|send query|submit|submit prompt|submit message|ask|run prompt|generate)(\s*[\(\[].*)?$/i.test(label) ||
      (el.matches('button[type=submit]')&&!label&&box.closest('form')===el.form);
  });
  for(let scope=box.parentElement;scope;scope=scope.parentElement){
    const buttons=candidates(scope);
    if(buttons.length===1){buttons[0].click();return 'Send clicked';}
    if(buttons.length>1)return 'Multiple send buttons';
    if(scope.matches('form,main,body'))break;
  }
  return 'Filled • send manually';
})

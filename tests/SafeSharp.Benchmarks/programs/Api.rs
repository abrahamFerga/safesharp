// The API of examples/v02 with the same design and the standard library only: each thread accepts one connection after the
// other and answers its requests, and the items are behind one lock.
use std::io::{ErrorKind, Read, Write};
use std::net::{TcpListener, TcpStream};
use std::sync::Mutex;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::Duration;

#[allow(dead_code)]
mod json {
    include!("Json.rs");

    pub fn format(text: &str) -> Result<String, String> {
        match Parser::parse(text.as_bytes()) {
            Err(error) => Err(format!("line {}, column {}: {}\n", error.line, error.column, error.message)),
            Ok(value) => {
                let mut writer = Writer::default();
                writer.write(&value);
                writer.output.push('\n');
                Ok(writer.output)
            }
        }
    }
}

const TIMEOUT: Duration = Duration::from_secs(5);
const MAX_HEAD: usize = 8 * 1024;
const MAX_BODY: usize = 1024 * 1024;
const MAX_ITEM: usize = 1024;

struct State { items: Mutex<Vec<Option<String>>>, stopping: AtomicBool, port: u16 }

struct Request { method: String, path: String, body: String, keeps: bool }

struct Reader { buffer: Vec<u8>, start: usize, end: usize }

fn reason(status: u16) -> &'static str {
    match status {
        200 => "OK",
        400 => "Bad Request",
        404 => "Not Found",
        405 => "Method Not Allowed",
        408 => "Request Timeout",
        413 => "Content Too Large",
        431 => "Request Header Fields Too Large",
        501 => "Not Implemented",
        505 => "HTTP Version Not Supported",
        _ => "Error",
    }
}

fn error(status: u16) -> (u16, String) { (status, format!("{}\n", reason(status))) }

impl Reader {
    // Err has the status to answer with, or 0 if nobody waits for an answer.
    fn read(&mut self, connection: &mut TcpStream) -> Result<Request, u16> {
        let head = self.head(connection)?;
        let text = &self.buffer[self.start..head];
        let mut lines = text.split_inclusive(|b| *b == b'\n').map(|l| &l[..l.len() - 2]);
        let line = lines.next().ok_or(400u16)?;
        if !line.iter().all(|b| (b' '..=b'~').contains(b)) { return Err(400); }
        let mut parts = line.splitn(3, |b| *b == b' ');
        let (method, path, version) = (parts.next().unwrap(), parts.next().ok_or(400u16)?, parts.next().ok_or(400u16)?);
        if method.is_empty() || path.first() != Some(&b'/') { return Err(400); }
        let new = version.eq_ignore_ascii_case(b"HTTP/1.1");
        if !new && !version.eq_ignore_ascii_case(b"HTTP/1.0") {
            return Err(if version.len() == 8 && version[..5].eq_ignore_ascii_case(b"http/") { 505 } else { 400 });
        }
        let (mut keeps, mut length) = (new, None);
        for line in lines {
            let colon = line.iter().position(|b| *b == b':').ok_or(400u16)?;
            let name = &line[..colon];
            if name.is_empty() || !name.iter().all(|b| (b'!'..=b'~').contains(b)) { return Err(400); }
            let value = line[colon + 1..].trim_ascii();
            if name.eq_ignore_ascii_case(b"content-length") {
                if value.is_empty() || !value.iter().all(u8::is_ascii_digit) { return Err(400); }
                let given = std::str::from_utf8(value).unwrap().parse::<usize>().unwrap_or(usize::MAX);
                if length.is_some_and(|l| l != given) { return Err(400); }
                length = Some(given);
            } else if name.eq_ignore_ascii_case(b"transfer-encoding") {
                return Err(501);
            } else if name.eq_ignore_ascii_case(b"connection") && value.eq_ignore_ascii_case(b"close") {
                keeps = false;
            }
        }
        let length = length.unwrap_or(0);
        if length > MAX_BODY { return Err(413); }
        let (method, path) = (String::from_utf8(method.to_vec()).unwrap(), String::from_utf8(path.to_vec()).unwrap());
        self.start = head + 2;
        if self.start + length > self.buffer.len() { self.buffer.resize(self.start + length, 0); }
        while self.end - self.start < length { self.more(connection)?; }
        let body = String::from_utf8(self.buffer[self.start..self.start + length].to_vec()).map_err(|_| 400u16)?;
        self.start += length;
        Ok(Request { method, path, body, keeps })
    }

    fn head(&mut self, connection: &mut TcpStream) -> Result<usize, u16> {
        self.buffer.copy_within(self.start..self.end, 0);
        self.end -= self.start;
        self.start = 0;
        let mut searched = 0;
        loop {
            if let Some(i) = self.buffer[searched..self.end].windows(4).position(|w| w == b"\r\n\r\n") { return Ok(searched + i + 2); }
            searched = self.end.saturating_sub(3);
            if self.end >= MAX_HEAD { return Err(431); }
            self.more(connection)?;
        }
    }

    fn more(&mut self, connection: &mut TcpStream) -> Result<(), u16> {
        let (count, late) = match connection.read(&mut self.buffer[self.end..]) {
            Ok(count) => (count, false),
            Err(error) => (0, matches!(error.kind(), ErrorKind::WouldBlock | ErrorKind::TimedOut)),
        };
        self.end += count;
        if count > 0 { Ok(()) } else if self.end == self.start { Err(0) } else if late { Err(408) } else { Err(400) }
    }
}

fn format(body: &str) -> (u16, String) {
    match json::format(body) { Ok(text) => (200, text), Err(text) => (400, text) }
}

fn answer(state: &State, request: &Request) -> (u16, String) {
    let method = request.method.as_str();
    match request.path.as_str() {
        "/health" => if method == "GET" { (200, "ok\n".to_string()) } else { error(405) },
        "/format" => if method == "POST" { format(&request.body) } else { error(405) },
        "/stop" => if method == "POST" { state.stopping.store(true, Ordering::Relaxed); (200, "stopping\n".to_string()) } else { error(405) },
        path => {
            let Some(number) = path.strip_prefix("/items/") else { return error(404) };
            if number.is_empty() || number.len() > 6 || !number.bytes().all(|b| b.is_ascii_digit()) { return error(404); }
            let id = number.parse::<usize>().unwrap();
            match method {
                "GET" => match state.items.lock().unwrap().get(id).cloned().flatten() { Some(text) => (200, text), None => error(404) },
                "PUT" if request.body.encode_utf16().count() > MAX_ITEM => error(413),
                "PUT" => {
                    let response = format(&request.body);
                    if response.0 != 200 { return response; }
                    match state.items.lock().unwrap().get_mut(id) { Some(item) => { *item = Some(response.1.clone()); response } None => error(404) }
                }
                _ => error(405),
            }
        }
    }
}

fn serve(state: &State, mut connection: TcpStream) {
    let mut reader = Reader { buffer: vec![0; MAX_HEAD], start: 0, end: 0 };
    let mut open = true;
    while open {
        let (status, body) = match reader.read(&mut connection) {
            Err(0) => return,
            Err(status) => { open = false; error(status) }
            Ok(request) => {
                let response = answer(state, &request);
                open = request.keeps && !state.stopping.load(Ordering::Relaxed);
                response
            }
        };
        let close = if open { "" } else { "Connection: close\r\n" };
        let text = format!("HTTP/1.1 {status} {}\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: {}\r\n{close}\r\n{body}", reason(status), body.len());
        if connection.write_all(text.as_bytes()).is_err() { return; }
    }
}

fn main() {
    let mut line = String::new();
    std::io::stdin().read_line(&mut line).unwrap();
    let port = line.trim().parse::<u16>().unwrap();
    line.clear();
    std::io::stdin().read_line(&mut line).unwrap();
    let threads = line.trim().parse::<usize>().unwrap();
    let listener = TcpListener::bind(("127.0.0.1", port)).unwrap();
    let state = State { items: Mutex::new(vec![None; 1000]), stopping: AtomicBool::new(false), port: listener.local_addr().unwrap().port() };
    println!("listening on 127.0.0.1:{}", state.port);
    std::thread::scope(|scope| {
        for _ in 0..threads {
            scope.spawn(|| {
                while !state.stopping.load(Ordering::Relaxed) {
                    let Ok((connection, _)) = listener.accept() else { return };
                    connection.set_nodelay(true).unwrap();
                    connection.set_read_timeout(Some(TIMEOUT)).unwrap();
                    connection.set_write_timeout(Some(TIMEOUT)).unwrap();
                    serve(&state, connection);
                }
                // The standard library cannot stop waiting, so each thread wakes the next one.
                let _ = TcpStream::connect(("127.0.0.1", state.port));
            });
        }
    });
}

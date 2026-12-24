use std::sync::Mutex;

struct Own {
    lock: Mutex<i32>,
}

fn change(lock: &Mutex<i32>, change: &mut Own) {
    let value = lock.lock().unwrap();
    change.lock = Mutex::new(*value);
}

fn main() {
    let mut own = Own { lock: Mutex::new(0) };
    change(&own.lock, &mut own);
}

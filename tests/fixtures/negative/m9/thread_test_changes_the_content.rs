use std::sync::{Condvar, Mutex};

struct State {
    number: i32,
}

fn can_change(value: &State) -> bool {
    value.number += 1;
    value.number > 3
}

fn main() {
    let state = Mutex::new(State { number: 0 });
    let changed = Condvar::new();
    let mut value = changed.wait_while(state.lock().unwrap(), |v| !can_change(v)).unwrap();
    value.number = 0;
}

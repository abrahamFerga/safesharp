use std::sync::Mutex;

struct State {
    number: i32,
}

fn main() {
    let state = Mutex::new(State { number: 0 });
    let mut value = state.lock().unwrap();
    let kept = Some(*value);
    value.number = kept.unwrap().number;
}

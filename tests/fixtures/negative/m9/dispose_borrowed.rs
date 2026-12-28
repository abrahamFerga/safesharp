struct Guard {
    value: i32,
}

impl Drop for Guard {
    fn drop(&mut self) {
        self.value = 0;
    }
}

fn read(guard: &mut Guard) -> i32 {
    let mine = *guard;
    mine.value
}

fn main() {
    read(&mut Guard { value: 1 });
}

use std::collections::*;
fn main() {
    let mut turns = VecDeque::new();
    for i in 1..4 {
        let mut queue = VecDeque::new();
        for k in 0..i { queue.push_back(i * 10 + k); }
        turns.push_back(queue);
    }
    turns.front_mut().unwrap().push_back(99);
    let mut steps = 0;
    while let Some(mut queue) = turns.pop_front() {
        if let Some(value) = queue.pop_front() {
            print!("{}\r\n", value);
            turns.push_back(queue);
        }
        steps += 1;
    }
    let mut stack: Vec<Vec<Box<[i32]>>> = vec![Vec::new()];
    stack.last_mut().unwrap().push(Box::new([1, 2]));
    stack.last_mut().unwrap().push(Box::new([3]));
    stack.push(Vec::new());
    while let Some(mut top) = stack.pop() {
        while let Some(array) = top.pop() { steps += array[0] * 100; }
    }
    std::process::exit(steps % 100);
}

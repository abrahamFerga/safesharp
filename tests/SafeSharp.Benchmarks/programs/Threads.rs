// The same work as Threads.cs, as is usual in Rust: a condition only where a thread waits for one, and one thread woken for one object.
// Condvar of the standard library calls the system for each notification, also if nobody waits.
use std::collections::VecDeque;
use std::hint::black_box;
use std::sync::{Condvar, Mutex};

struct Item { number: i32, data: Box<[i32]> }

impl Item {
    fn new(number: i32) -> Box<Item> {
        let mut data = vec![0; 4].into_boxed_slice();
        data[(number & 3) as usize] = number;
        Box::new(Item { number, data })
    }
}

fn program() -> i32 {
    let mut kind = String::new();
    std::io::stdin().read_line(&mut kind).unwrap();
    let mut number = String::new();
    std::io::stdin().read_line(&mut number).unwrap();
    let threads: usize = number.trim().parse().unwrap();
    let numbers: Vec<i32> = (0..1_000_000).collect();
    let total = Mutex::new(0i64);
    let items: Mutex<VecDeque<Box<Item>>> = Mutex::new(VecDeque::new());
    let filled = Condvar::new();
    let turn = Mutex::new(0i32);
    let passed = Condvar::new();
    let work = |thread: usize| match kind.trim() {
        "sum" => {
            let size = numbers.len() / threads;
            let mut sum = 0i64;
            for round in 0..1_000 {
                for i in thread * size..(thread + 1) * size { sum = sum.wrapping_add((numbers[i] ^ round) as i64); }
            }
            *total.lock().unwrap() += sum;
        }
        "lock" => for _ in 0..8_000_000 / threads { { let mut value = total.lock().unwrap(); *value += 1; black_box(*value); } },
        "queue" => {
            let mut sum = 0i64;
            for i in 0..2_000_000 / threads {
                items.lock().unwrap().push_back(Item::new(i as i32));
                filled.notify_one();
                let mut queue = filled.wait_while(items.lock().unwrap(), |q| q.is_empty()).unwrap();
                let item = queue.pop_front().unwrap();
                sum += (item.number + item.data[(item.number & 3) as usize]) as i64;
            }
            *total.lock().unwrap() += sum;
        }
        "turns" => {
            for _ in 0..200_000 / threads {
                *passed.wait_while(turn.lock().unwrap(), |t| *t as usize % threads != thread).unwrap() += 1;
                passed.notify_all();
            }
            *total.lock().unwrap() += thread as i64 + 1;
        }
        "allocate" => {
            let mut sum = 0i64;
            for round in 0..1_600 / threads {
                let mut list = Vec::new();
                for i in 0..6_250 { list.push(black_box(Item::new(i))); }
                sum += list[round].data[round & 3] as i64;
            }
            *total.lock().unwrap() += if sum > 0 { 1 } else { 0 };
        }
        _ => std::process::exit(2),
    };
    std::thread::scope(|scope| for thread in 0..threads {
        let work = &work;
        std::thread::Builder::new().stack_size(16 * 1024 * 1024).spawn_scoped(scope, move || work(thread)).unwrap();
    });
    print!("{}{}", total.lock().unwrap(), if cfg!(windows) { "\r\n" } else { "\n" });
    42
}
